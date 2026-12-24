using System.Runtime.InteropServices;
using Watchious.Essentials;

namespace Watchious.Health;

// A position as the watch's native code gives it and as a RouteFiles file has it: 8 numbers, which are latitude, longitude,
// altitude, horizontal accuracy, vertical accuracy, speed, course and the time in seconds since 1970. NaN is unknown.
internal static class RouteEncoding
{
    public const int NumbersPerLocation = 8;

    public static List<Location> Decode(ReadOnlySpan<double> numbers)
    {
        var locations = new List<Location>(numbers.Length / NumbersPerLocation);
        for (; numbers.Length >= NumbersPerLocation; numbers = numbers[NumbersPerLocation..])
        {
            locations.Add(new Location(numbers[0], numbers[1], DateTimeOffset.FromUnixTimeMilliseconds((long)Math.Round(numbers[7] * 1000)))
            {
                Altitude = ToKnown(numbers[2]),
                Accuracy = ToKnown(numbers[3]),
                VerticalAccuracy = ToKnown(numbers[4]),
                Speed = ToKnown(numbers[5]),
                Course = ToKnown(numbers[6]),
            });
        }

        return locations;
    }

    public static double[] Encode(IEnumerable<Location> locations)
    {
        return
        [
            .. locations.SelectMany(location => new[]
            {
                location.Latitude,
                location.Longitude,
                location.Altitude ?? double.NaN,
                location.Accuracy ?? double.NaN,
                location.VerticalAccuracy ?? double.NaN,
                location.Speed ?? double.NaN,
                location.Course ?? double.NaN,
                location.Timestamp.ToUnixTimeMilliseconds() / 1000d,
            }),
        ];
    }

    private static double? ToKnown(double number)
    {
        return double.IsNaN(number) ? null : number;
    }
}

// Where the route of a workout is kept until the app has it: one file for each workout, of its own because a run of hours has
// thousands of positions, and the rest of the workout is written anew each time.
internal sealed class RouteFiles(string folder)
{
    private const int LocationSize = RouteEncoding.NumbersPerLocation * sizeof(double);

    public static RouteFiles InAppData()
    {
        return new RouteFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Watchious", "routes"));
    }

    // index is the number of positions that the file already has, so that a write that failed halfway is just done again.
    public void Write(string workoutId, int index, IReadOnlyCollection<Location> locations)
    {
        Directory.CreateDirectory(folder);
        using var file = new FileStream(GetPath(workoutId), FileMode.OpenOrCreate, FileAccess.Write);
        file.Position = (long)index * LocationSize;
        file.Write(MemoryMarshal.AsBytes(RouteEncoding.Encode(locations).AsSpan()));
    }

    // Empty when there is none, and when it can't be read.
    public List<Location> Load(string workoutId)
    {
        try
        {
            var path = GetPath(workoutId);
            if (!File.Exists(path))
            {
                return [];
            }

            var bytes = File.ReadAllBytes(path);
            return RouteEncoding.Decode(MemoryMarshal.Cast<byte, double>(bytes.AsSpan(0, bytes.Length - bytes.Length % LocationSize)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public void Delete(string workoutId)
    {
        try
        {
            var path = GetPath(workoutId);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A file too many, which nothing reads any more.
        }
    }

    private string GetPath(string workoutId)
    {
        return Path.Combine(folder, $"{workoutId}.route");
    }
}
