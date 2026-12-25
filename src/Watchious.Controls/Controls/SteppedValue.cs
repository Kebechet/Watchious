using Microsoft.AspNetCore.Components;

namespace Watchious.Controls;

// What the controls have in common whose value goes up and down in steps within a range.
internal static class SteppedValue
{
    public static void CheckRange(double minimum, double maximum, string minimumName, string maximumName)
    {
        if (!(minimum <= maximum))
        {
            throw new ArgumentOutOfRangeException(maximumName, maximum, $"{maximumName} must not be less than {minimumName} ({minimum}).");
        }
    }

    public static void CheckStep(double step, string stepName)
    {
        if (!(step > 0) || double.IsInfinity(step))
        {
            throw new ArgumentOutOfRangeException(stepName, step, $"{stepName} must be a positive number.");
        }
    }

    public static double Within(double value, double minimum, double maximum)
    {
        return double.IsNaN(value) ? minimum : Math.Clamp(value, minimum, maximum);
    }

    // The page decides, as with Toggle: a page that refuses the new value keeps the old one.
    public static Task ChangeAsync(NativeEventArgs args, EventCallback<double> valueChanged, double minimum, double maximum)
    {
        return ProtocolValue.TryParseDouble(args.Value, out var value) ? valueChanged.InvokeAsync(Math.Clamp(value, minimum, maximum)) : Task.CompletedTask;
    }
}
