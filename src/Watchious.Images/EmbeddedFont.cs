using SkiaSharp;

namespace Watchious.Images;

// The fonts in Fonts/. A build machine may have none of its own.
internal static class EmbeddedFont
{
    public static byte[] Read(string fileName)
    {
        using var resource = typeof(EmbeddedFont).Assembly.GetManifestResourceStream(fileName)!;
        using var copy = new MemoryStream();
        resource.CopyTo(copy);
        return copy.ToArray();
    }

    public static SKTypeface Load(string fileName)
    {
        using var data = SKData.CreateCopy(Read(fileName));
        return SKTypeface.FromData(data);
    }
}
