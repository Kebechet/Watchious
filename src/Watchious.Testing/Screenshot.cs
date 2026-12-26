using System.Buffers.Binary;
using System.IO.Compression;

namespace Watchious.Testing;

// What a watch's screen shows. The tools of both watches write it with an alpha channel, although nothing on it is transparent, and neither
// Google Play nor the App Store takes a picture that has one.
internal sealed class Screenshot
{
    // How long the screen has to stay the same: longer than the scroll bar that Wear OS shows for a moment when a page opens.
    private static readonly TimeSpan Rest = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    private const int BytesPerPixel = 3;
    private static readonly byte[] Signature = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] ChecksumTable = CreateChecksumTable();

    // Red, green and blue of each pixel, row by row.
    private readonly byte[] _pixels;

    private Screenshot(int width, int height, byte[] pixels)
    {
        Width = width;
        Height = height;
        _pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    // Takes pictures until the screen rests, as after an animation. One that never does, such as with a timer, is taken as it is at the end.
    // A slow watch needs seconds for a picture, which can show the screen as it was when they began. So what counts is the time from the end of
    // one picture to the beginning of another that is the same.
    public static async Task<Screenshot> TakeAtRestAsync(Func<Task<Screenshot>> takeAsync, TimeProvider time, CancellationToken cancellationToken)
    {
        var start = time.GetTimestamp();
        var screenshot = await takeAsync();
        var lastChange = time.GetTimestamp();
        var rest = TimeSpan.Zero;
        while (rest < Rest && time.GetElapsedTime(start) < LongestWait)
        {
            await Task.Delay(Pause, time, cancellationToken);
            rest = time.GetElapsedTime(lastChange);
            var next = await takeAsync();
            if (!next.IsSameAs(screenshot))
            {
                screenshot = next;
                lastChange = time.GetTimestamp();
                rest = TimeSpan.Zero;
            }
        }

        return screenshot;
    }

    // Reads the kind of PNG that adb, simctl and devicectl write: 8 bits per color, with or without an alpha channel.
    public static Screenshot Read(byte[] png)
    {
        if (!png.AsSpan().StartsWith(Signature))
        {
            throw new InvalidOperationException($"The watch gave no picture of its screen: {System.Text.Encoding.UTF8.GetString(png.AsSpan(0, Math.Min(png.Length, 200))).Trim()}");
        }

        var (width, height, bytesPerPixel) = (0, 0, 0);
        using var compressed = new MemoryStream();
        var position = Signature.Length;
        while (position < png.Length)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(position));
            var type = png.AsSpan(position + 4, 4);
            var data = png.AsSpan(position + 8, length);
            if (type.SequenceEqual("IHDR"u8))
            {
                (width, height) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]));
                bytesPerPixel = data[8..] switch
                {
                    [8, 2, _, _, 0] => 3,
                    [8, 6, _, _, 0] => 4,
                    _ => throw new NotSupportedException($"The watch's picture is another kind of PNG than expected: {Convert.ToHexString(data)}."),
                };
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                compressed.Write(data);
            }

            position += length + 12;
        }

        compressed.Position = 0;
        using var decompressor = new ZLibStream(compressed, CompressionMode.Decompress);
        var rowLength = width * bytesPerPixel;
        var rows = new byte[height * (rowLength + 1)];
        decompressor.ReadExactly(rows);
        return new Screenshot(width, height, ReadPixels(rows, width, height, bytesPerPixel));
    }

    public bool IsSameAs(Screenshot other)
    {
        return Width == other.Width && Height == other.Height && _pixels.AsSpan().SequenceEqual(other._pixels);
    }

    public byte[] ToPng()
    {
        using var png = new MemoryStream();
        png.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Height);
        // 8 bits for each of red, green and blue.
        header[8] = 8;
        header[9] = 2;
        WriteChunk(png, "IHDR"u8, header);
        WriteChunk(png, "sRGB"u8, [0]);

        using var compressed = new MemoryStream();
        using (var compressor = new ZLibStream(compressed, CompressionLevel.SmallestSize, leaveOpen: true))
        {
            var rowLength = Width * BytesPerPixel;
            for (var row = 0; row < Height; row++)
            {
                // The row's filter: none.
                compressor.WriteByte(0);
                compressor.Write(_pixels, row * rowLength, rowLength);
            }
        }

        WriteChunk(png, "IDAT"u8, compressed.ToArray());
        WriteChunk(png, "IEND"u8, []);
        return png.ToArray();
    }

    // Undoes the filter that each row begins with (https://www.w3.org/TR/png-3/#9Filters), and leaves out the alpha channel. What is transparent
    // was black on the watch.
    private static byte[] ReadPixels(byte[] rows, int width, int height, int bytesPerPixel)
    {
        var rowLength = width * bytesPerPixel;
        var pixels = new byte[width * height * BytesPerPixel];
        var previous = new byte[rowLength];
        for (var y = 0; y < height; y++)
        {
            var filter = rows[y * (rowLength + 1)];
            var row = rows.AsSpan(y * (rowLength + 1) + 1, rowLength);
            for (var x = 0; x < rowLength; x++)
            {
                int left = x < bytesPerPixel ? 0 : row[x - bytesPerPixel];
                int above = previous[x];
                int aboveLeft = x < bytesPerPixel ? 0 : previous[x - bytesPerPixel];
                row[x] += (byte)(filter switch
                {
                    0 => 0,
                    1 => left,
                    2 => above,
                    3 => (left + above) / 2,
                    4 => Closest(left, above, aboveLeft),
                    _ => throw new NotSupportedException($"The watch's picture has a row with the filter {filter}, which PNG doesn't know."),
                });
            }

            for (var x = 0; x < width; x++)
            {
                var pixel = row.Slice(x * bytesPerPixel, bytesPerPixel);
                var alpha = bytesPerPixel == 4 ? pixel[3] : byte.MaxValue;
                for (var color = 0; color < BytesPerPixel; color++)
                {
                    pixels[(y * width + x) * BytesPerPixel + color] = (byte)(pixel[color] * alpha / byte.MaxValue);
                }
            }

            row.CopyTo(previous);
        }

        return pixels;
    }

    // PNG's Paeth filter.
    private static int Closest(int left, int above, int aboveLeft)
    {
        var estimate = left + above - aboveLeft;
        var (toLeft, toAbove, toAboveLeft) = (Math.Abs(estimate - left), Math.Abs(estimate - above), Math.Abs(estimate - aboveLeft));
        if (toLeft <= toAbove && toLeft <= toAboveLeft)
        {
            return left;
        }

        return toAbove <= toAboveLeft ? above : aboveLeft;
    }

    private static void WriteChunk(MemoryStream png, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        png.Write(type);
        png.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, ~AddToChecksum(AddToChecksum(uint.MaxValue, type), data));
        png.Write(number);
    }

    // CRC-32, which .NET has in a package only (System.IO.Hashing).
    private static uint AddToChecksum(uint checksum, ReadOnlySpan<byte> data)
    {
        foreach (var value in data)
        {
            checksum = ChecksumTable[(byte)(checksum ^ value)] ^ (checksum >> 8);
        }

        return checksum;
    }

    private static uint[] CreateChecksumTable()
    {
        var table = new uint[256];
        for (var index = 0u; index < table.Length; index++)
        {
            var value = index;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) == 1 ? 0xEDB88320 ^ (value >> 1) : value >> 1;
            }

            table[index] = value;
        }

        return table;
    }
}
