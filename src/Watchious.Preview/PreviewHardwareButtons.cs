using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Preview;

// The extra buttons of a Wear OS watch: as many as the page says, which simulation.js draws, or those of live mode's watch.
internal sealed class PreviewHardwareButtons(PreviewWatch watch, WatchEvents events, ILogger logger) : IHardwareButtons
{
    public event EventHandler<HardwareButtonPressedEventArgs>? ButtonPressed;

    public bool IsSupported => Buttons.Count > 0;

    public IReadOnlyList<HardwareButtonInfo> Buttons
    {
        get
        {
            if (watch.Platform == PreviewPlatform.watchOS)
            {
                return [];
            }

            return watch.Find("HardwareButtons") switch
            {
                FeatureSource.Simulated => Simulate(watch.Settings.HardwareButtonCount),
                FeatureSource.Watch => watch.Device.HardwareButtons,
                _ => [],
            };
        }
    }

    // Whether the app has used it.
    public bool Press(HardwareButton button)
    {
        // Then the button belongs to the watch face.
        if (watch.Settings.AppState != AppState.Active)
        {
            return false;
        }

        var args = new HardwareButtonPressedEventArgs(button);
        events.Raise(ButtonPressed, this, args);
        if (!args.IsHandled)
        {
            logger.LogInformation("{Button} pressed, which the app leaves to the watch.", button);
        }

        return args.IsHandled;
    }

    // At 2, 4 and 9 o'clock. The power button of most watches is at 3 o'clock.
    private HardwareButtonInfo[] Simulate(int count)
    {
        var screen = watch.Screen;
        var width = screen.Display.Width / screen.Display.Density;
        var height = screen.Display.Height / screen.Display.Density;
        HardwareButtonInfo[] all = screen.IsRound
            ?
            [
                OnTheEdge(HardwareButton.Stem1, "Top right", 30),
                OnTheEdge(HardwareButton.Stem2, "Bottom right", -30),
                OnTheEdge(HardwareButton.Stem3, "Center left", 180),
            ]
            :
            [
                new HardwareButtonInfo(HardwareButton.Stem1, "Top, right side", width, height / 4),
                new HardwareButtonInfo(HardwareButton.Stem2, "Bottom, right side", width, height * 3 / 4),
                new HardwareButtonInfo(HardwareButton.Stem3, "Center left", 0, height / 2),
            ];
        return all[..count];

        // Counted from 3 o'clock, against the clock.
        HardwareButtonInfo OnTheEdge(HardwareButton button, string label, double degrees)
        {
            var (sin, cos) = Math.SinCos(double.DegreesToRadians(degrees));
            return new HardwareButtonInfo(button, label, width / 2 * (1 + cos), height / 2 * (1 - sin));
        }
    }
}
