namespace Watchious.Essentials;

// The vibration of each HapticFeedback, as Wear OS has none per meaning. Steps are effects that the watch's maker tuned. Not every
// watch has them, and Android plays nothing at all then, so Rhythm tells the meanings apart by short and long pulses only.
// Here rather than in the Wear OS host, as live mode sends them to its watch (Watchious.Preview's LiveWatch.cs).
internal sealed record HapticPattern(HapticStep[] Steps, long[] Rhythm)
{
    public static HapticPattern Of(HapticFeedback feedback)
    {
        return feedback switch
        {
            HapticFeedback.Success => new([new(HapticPrimitive.Click), new(HapticPrimitive.QuickRise, 80)], [0, 30, 70, 30, 70, 100]),
            HapticFeedback.Failure => new([new(HapticPrimitive.Thud), new(HapticPrimitive.Thud, 100)], [0, 150, 80, 150, 80, 150]),
            HapticFeedback.Notification => new([new(HapticPrimitive.Click), new(HapticPrimitive.Click, 200)], [0, 60, 250, 60]),
            HapticFeedback.Start => new([new(HapticPrimitive.SlowRise)], [0, 300]),
            HapticFeedback.Stop => new([new(HapticPrimitive.QuickFall), new(HapticPrimitive.Thud, 80)], [0, 150, 80, 300]),
            HapticFeedback.Retry => new([new(HapticPrimitive.Spin)], [0, 30, 50, 30, 50, 30, 50, 30]),
            HapticFeedback.DirectionUp => new([new(HapticPrimitive.QuickRise)], [0, 30, 60, 100]),
            HapticFeedback.DirectionDown => new([new(HapticPrimitive.QuickFall)], [0, 100, 60, 30]),
            // As the tones of an Apple Watch: high and low for left, low and high for right
            // (https://support.apple.com/guide/watch/apdea7480950/watchos).
            HapticFeedback.NavigationLeftTurn => new(
                [new(HapticPrimitive.Click), new(HapticPrimitive.Thud, 80), new(HapticPrimitive.Click, 300), new(HapticPrimitive.Thud, 80)],
                [0, 30, 80, 100, 300, 30, 80, 100]),
            HapticFeedback.NavigationRightTurn => new(
                [new(HapticPrimitive.Thud), new(HapticPrimitive.Click, 80), new(HapticPrimitive.Thud, 300), new(HapticPrimitive.Click, 80)],
                [0, 100, 80, 30, 300, 100, 80, 30]),
            HapticFeedback.NavigationGenericManeuver => new(
                [new(HapticPrimitive.Click), new(HapticPrimitive.Click, 100), new(HapticPrimitive.Click, 100)],
                [0, 60, 100, 60, 100, 60]),
            _ => new([new(HapticPrimitive.Click)], [0, 30]),
        };
    }
}

// Delay is the pause before it, in milliseconds. Below 50 a wearer doesn't feel one:
// https://developer.android.com/develop/ui/views/haptics/custom-haptic-effects
internal readonly record struct HapticStep(HapticPrimitive Primitive, int Delay = 0);

// The values of Android's VibrationEffect.Composition.PRIMITIVE_*.
internal enum HapticPrimitive
{
    Click = 1,
    Thud = 2,
    Spin = 3,
    QuickRise = 4,
    SlowRise = 5,
    QuickFall = 6,
}
