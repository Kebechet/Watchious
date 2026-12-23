using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Watchious.Essentials;

namespace Watchious.Push;

// Takes what the platform delivers to the app's handlers, and then to the events of IPushNotifications, so that a page reads
// what a handler has just written.
internal sealed class PushReceiver(IServiceProvider services, WatchEvents events) : IHostedService
{
    private const string TokenKey = "watchious_push_token";

    private static readonly TimeSpan StartTime = TimeSpan.FromSeconds(10);

    // The platforms' callbacks are static, and a push may be what starts the process.
    private static readonly TaskCompletionSource<PushReceiver> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // How long a handler gets before its token is cancelled. watchOS ends an app that takes 30 seconds, and Firebase asks for
    // less than 10.
    public TimeSpan HandlerTime { get; set; } = TimeSpan.FromSeconds(8);

    public event EventHandler<PushTokenChangedEventArgs>? TokenChanged;

    public event EventHandler<PushReceivedEventArgs>? NotificationReceived;

    private IPreferences Preferences => services.GetRequiredService<IPreferences>();

    public static Task<PushReceiver> WaitForStartAsync()
    {
        return Started.Task.WaitAsync(StartTime);
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Started.TrySetResult(this);
        // Creating the service gives the platform its callbacks.
        services.GetRequiredService<IPushNotifications>();
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }

    // Completes when the app's handlers have, so that the host can tell the watch that the app is done.
    public async Task HandleAsync(PushMessage message)
    {
        await CallHandlersAsync((handler, cancellationToken) => handler.OnReceivedAsync(message, cancellationToken), nameof(IPushHandler.OnReceivedAsync));
        events.Raise(NotificationReceived, this, new PushReceivedEventArgs(message));
    }

    // Firebase leaves an alert to the app while the app is on the screen. As in the background, a channel that the app doesn't
    // have becomes the default one.
    public Task ShowAsync(LocalNotification notification)
    {
        var isKnownChannel = services.GetRequiredService<NotificationOptions>().Channels.Any(channel => channel.Id == notification.ChannelId);
        var shown = isKnownChannel ? notification : notification with { ChannelId = null };
        return events.RunAsync(() => services.GetRequiredService<ILocalNotifications>().ShowAsync(shown), nameof(IPushNotifications));
    }

    // The platform gives the same token again and again, and the first one is what RegisterAsync returns.
    public async Task HandleTokenAsync(string token)
    {
        var previous = Preferences.Get(TokenKey, null);
        Preferences.Set(TokenKey, token);
        if (previous is null || previous == token)
        {
            return;
        }

        await CallHandlersAsync((handler, cancellationToken) => handler.OnTokenChangedAsync(token, cancellationToken), nameof(IPushHandler.OnTokenChangedAsync));
        events.Raise(TokenChanged, this, new PushTokenChangedEventArgs(token));
    }

    public void ForgetToken()
    {
        Preferences.Remove(TokenKey);
    }

    private Task CallHandlersAsync(Func<IPushHandler, CancellationToken, Task> call, string name)
    {
        return events.RunHandlersAsync(services, HandlerTime, $"{nameof(IPushHandler)}.{name}", call);
    }
}
