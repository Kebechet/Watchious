using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Messaging;

// What came from the phone, on its way to the app: first to the IPhoneMessageHandlers and then to the events of
// IPhoneMessaging, so that a page reads what a handler has just written. One after the other, in the order it came.
internal sealed class PhoneInbox(IServiceProvider services, WatchEvents events, string userInfosPath)
{
    private readonly Lock _lock = new();
    private readonly JsonListFile<ReceivedUserInfo> _file = new(userInfosPath, PhoneInboxJsonContext.Default.ListReceivedUserInfo);
    private readonly HashSet<string> _failedUserInfos = [];
    private List<ReceivedUserInfo>? _userInfos;
    private Task _lastDelivery = Task.CompletedTask;
    private EventHandler<PhoneUserInfoReceivedEventArgs>? _userInfoReceived;

    // How long a handler gets before its token is cancelled: the watch gives a closed app only a short time.
    public TimeSpan HandlerTime { get; set; } = TimeSpan.FromSeconds(8);

    public event EventHandler<PhoneMessageReceivedEventArgs>? MessageReceived;

    public event EventHandler<PhoneUserInfoReceivedEventArgs>? UserInfoReceived
    {
        add
        {
            lock (_lock)
            {
                _userInfoReceived += value;
            }

            _ = DeliverUserInfosAsync();
        }

        remove
        {
            lock (_lock)
            {
                _userInfoReceived -= value;
            }
        }
    }

    // Completes when the app has handled it, as the other two.
    public Task DeliverMessageAsync(PhoneMessageReceivedEventArgs message)
    {
        return EnqueueAsync(async () =>
        {
            await CallHandlersAsync((handler, cancellationToken) => handler.OnMessageReceivedAsync(message, cancellationToken), nameof(IPhoneMessageHandler.OnMessageReceivedAsync));
            events.Raise(MessageReceived, this, message);
        });
    }

    // Keeps the user info in a file until the app has handled it, since the platform gives it only once. Returns false when it
    // couldn't be written; it is delivered all the same.
    public bool AddUserInfo(string id, IReadOnlyDictionary<string, string> values)
    {
        lock (_lock)
        {
            var userInfos = LoadUserInfos();
            if (!userInfos.Any(userInfo => userInfo.Id == id))
            {
                userInfos.Add(new ReceivedUserInfo(id, new Dictionary<string, string>(values)));
            }

            return SaveUserInfos();
        }
    }

    // Those that nobody has handled yet, also from an earlier run of the app.
    public Task DeliverUserInfosAsync()
    {
        return EnqueueAsync(DeliverWaitingUserInfosAsync);
    }

    private async Task DeliverWaitingUserInfosAsync()
    {
        ReceivedUserInfo[] waiting;
        lock (_lock)
        {
            waiting = [.. LoadUserInfos().Where(userInfo => !_failedUserInfos.Contains(userInfo.Id))];
        }

        var hasHandlers = services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IPhoneMessageHandler));
        foreach (var userInfo in waiting)
        {
            if (_userInfoReceived is null && !hasHandlers)
            {
                return;
            }

            var isHandled = await CallHandlersAsync(
                (handler, cancellationToken) => handler.OnUserInfoReceivedAsync(userInfo.Values, cancellationToken),
                nameof(IPhoneMessageHandler.OnUserInfoReceivedAsync));
            if (!isHandled)
            {
                _failedUserInfos.Add(userInfo.Id);
                continue;
            }

            events.Raise(_userInfoReceived, this, new PhoneUserInfoReceivedEventArgs(userInfo.Values), nameof(UserInfoReceived));
            lock (_lock)
            {
                LoadUserInfos().RemoveAll(other => other.Id == userInfo.Id);
                SaveUserInfos();
            }
        }
    }

    private Task<bool> CallHandlersAsync(Func<IPhoneMessageHandler, CancellationToken, Task> call, string name)
    {
        return events.RunHandlersAsync(services, HandlerTime, $"{nameof(IPhoneMessageHandler)}.{name}", call);
    }

    private Task EnqueueAsync(Func<Task> deliver)
    {
        lock (_lock)
        {
            var previous = _lastDelivery;
            return _lastDelivery = Task.Run(async () =>
            {
                await previous;
                await events.RunAsync(deliver, nameof(IPhoneMessaging));
            });
        }
    }

    private List<ReceivedUserInfo> LoadUserInfos()
    {
        return _userInfos ??= _file.Load();
    }

    private bool SaveUserInfos()
    {
        try
        {
            _file.Save(_userInfos!);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            events.ReportFailure(nameof(IPhoneMessaging), exception);
            return false;
        }
    }
}

internal sealed record ReceivedUserInfo(string Id, Dictionary<string, string> Values);

[JsonSerializable(typeof(List<ReceivedUserInfo>))]
internal sealed partial class PhoneInboxJsonContext : JsonSerializerContext;
