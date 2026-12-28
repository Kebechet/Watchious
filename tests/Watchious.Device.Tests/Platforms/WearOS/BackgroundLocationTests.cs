using Android.App;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class BackgroundLocationTests(IGeolocation geolocation) : IDisposable
{
    private const string Text = "Watchious's way";

    public void Dispose()
    {
        geolocation.StopListeningForeground();
    }

    public async Task OngoingActivityIsThereWhileTheAppListens()
    {
        // Act
        await ListenAsync(new BackgroundListening { Text = Text });
        // Android would otherwise hold it back for ten.
        await Eventually.IsTrueAsync(IsShown, TimeSpan.FromSeconds(8));
        geolocation.StopListeningForeground();

        // Assert
        await Eventually.IsTrueAsync(() => !IsShown());
    }

    public async Task ListeningOnTheScreenShowsNothing()
    {
        // Act
        await ListenAsync(null);
        await Task.Delay(500);

        // Assert
        Assert.False(IsShown());
    }

    public async Task OfTwoStartsAtOnceOneListensAndTheOtherThrows()
    {
        // Act
        var starts = new[] { TryListenAsync(), TryListenAsync() };
        var answers = await Task.WhenAll(starts).WaitAsync(TimeSpan.FromSeconds(20));

        // Assert
        Assert.Equal(1, answers.Count(isListening => isListening));
        Assert.True(geolocation.IsListeningForeground);

        async Task<bool> TryListenAsync()
        {
            try
            {
                await ListenAsync(new BackgroundListening { Text = Text });
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    private async Task ListenAsync(BackgroundListening? background)
    {
        var isStarted = await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = background });
        if (!isStarted)
        {
            Assert.Skip("The watch's location is turned off.");
        }
    }

    private static bool IsShown()
    {
        return NotificationManager.FromContext(Application.Context)!.GetActiveNotifications()!
            .Any(notification => notification.Notification!.Extras!.GetString(Notification.ExtraText) == Text);
    }
}
