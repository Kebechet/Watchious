using System.Collections.ObjectModel;

namespace Watchious.Essentials;

// ActionId is null for a tap on the notification itself.
internal sealed record NotificationResponse(int Id, string? ActionId, string? Text, IReadOnlyDictionary<string, string>? Data);

// Takes what the user did with a notification from the host to the app's INotificationHandlers, and then to the events of
// ILocalNotifications, so that a page reads what a handler has just written.
internal sealed class NotificationResponses
{
    private readonly IServiceProvider _services;
    private readonly WatchEvents _events;
    private readonly Action<string, Exception> _onHandlerFailed;
    private readonly WaitingEvent<NotificationTappedEventArgs> _tapped;
    private readonly WaitingEvent<NotificationActionEventArgs> _actionInvoked;

    public NotificationResponses(IServiceProvider services, WatchEvents events, Action<string, Exception> onHandlerFailed)
    {
        _services = services;
        _events = events;
        _onHandlerFailed = onHandlerFailed;
        _tapped = new WaitingEvent<NotificationTappedEventArgs>((subscribers, args) => Raise(subscribers, args, nameof(ILocalNotifications.NotificationTapped)));
        _actionInvoked = new WaitingEvent<NotificationActionEventArgs>((subscribers, args) => Raise(subscribers, args, nameof(ILocalNotifications.ActionInvoked)));
    }

    public event EventHandler<NotificationTappedEventArgs>? Tapped
    {
        add => _tapped.Add(value);
        remove => _tapped.Remove(value);
    }

    public event EventHandler<NotificationActionEventArgs>? ActionInvoked
    {
        add => _actionInvoked.Add(value);
        remove => _actionInvoked.Remove(value);
    }

    // Completes when the app's handlers have, so that the host can tell the watch that the app is done.
    public async Task HandleAsync(NotificationResponse response)
    {
        var data = response.Data ?? ReadOnlyDictionary<string, string>.Empty;
        var handlers = FindHandlers();
        if (response.ActionId is null)
        {
            var tap = new NotificationTappedEventArgs(response.Id, data);
            await CallAsync(handlers, handler => handler.OnTappedAsync(tap), nameof(INotificationHandler.OnTappedAsync));
            _tapped.Raise(tap, waitsForSubscriber: handlers.Length == 0);
            return;
        }

        var action = new NotificationActionEventArgs(response.Id, response.ActionId, response.Text, data);
        await CallAsync(handlers, handler => handler.OnActionAsync(action), nameof(INotificationHandler.OnActionAsync));
        _actionInvoked.Raise(action, waitsForSubscriber: handlers.Length == 0);
    }

    // Looked up here rather than injected: a handler that shows a notification needs ILocalNotifications, which needs this.
    private INotificationHandler[] FindHandlers()
    {
        try
        {
            return [.. (IEnumerable<INotificationHandler>)_services.GetService(typeof(IEnumerable<INotificationHandler>))!];
        }
        catch (Exception exception)
        {
            _onHandlerFailed(nameof(INotificationHandler), exception);
            return [];
        }
    }

    private async Task CallAsync(INotificationHandler[] handlers, Func<INotificationHandler, Task> call, string name)
    {
        foreach (var handler in handlers)
        {
            try
            {
                await call(handler);
            }
            catch (Exception exception)
            {
                _onHandlerFailed($"{nameof(INotificationHandler)}.{name}", exception);
            }
        }
    }

    private void Raise<TEventArgs>(EventHandler<TEventArgs> subscribers, TEventArgs args, string eventName)
    {
        _events.Raise(subscribers, _services.GetService(typeof(ILocalNotifications)) ?? this, args, eventName);
    }

    // A tap that starts the app comes before the page that wants to know about it, so one that nobody took waits for the
    // event's first subscriber.
    private sealed class WaitingEvent<TEventArgs>(Action<EventHandler<TEventArgs>, TEventArgs> raise)
    {
        private readonly Lock _lock = new();
        private EventHandler<TEventArgs>? _subscribers;
        private List<TEventArgs> _waiting = [];

        public void Add(EventHandler<TEventArgs>? subscriber)
        {
            if (subscriber is null)
            {
                return;
            }

            List<TEventArgs> waiting;
            lock (_lock)
            {
                _subscribers += subscriber;
                waiting = _waiting;
                _waiting = [];
            }

            foreach (var args in waiting)
            {
                raise(subscriber, args);
            }
        }

        public void Remove(EventHandler<TEventArgs>? subscriber)
        {
            lock (_lock)
            {
                _subscribers -= subscriber;
            }
        }

        public void Raise(TEventArgs args, bool waitsForSubscriber)
        {
            EventHandler<TEventArgs>? subscribers;
            lock (_lock)
            {
                subscribers = _subscribers;
                if (subscribers is null && waitsForSubscriber)
                {
                    _waiting.Add(args);
                }
            }

            if (subscribers is not null)
            {
                raise(subscribers, args);
            }
        }
    }
}
