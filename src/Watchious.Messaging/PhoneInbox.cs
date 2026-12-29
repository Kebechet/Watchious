using System.Text.Json.Serialization;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;

namespace Watchious.Messaging;

// What came from the phone, on its way to the app: first to the IPhoneMessageHandlers and then to the events of
// IPhoneMessaging, so that a page reads what a handler has just written. One after the other, in the order it came.
internal sealed class PhoneInbox(IServiceProvider services, WatchEvents events, string folder)
{
    public const string ListFileName = "inbox.json";
    private const string ContextFileName = "context.json";

    private const char FileNameSeparator = '-';

    private readonly Lock _lock = new();
    private readonly JsonListFile<PhoneInboxItem> _list = new(Path.Combine(folder, ListFileName), PhoneInboxJsonContext.Default.ListPhoneInboxItem);
    // The last application context that the handlers got: the only item, if any.
    private readonly JsonListFile<PhoneInboxItem> _handledContext = new(Path.Combine(folder, ContextFileName), PhoneInboxJsonContext.Default.ListPhoneInboxItem);
    private readonly HashSet<string> _failedItems = [];
    private List<PhoneInboxItem>? _items;
    private Task _lastDelivery = Task.CompletedTask;
    private EventHandler<PhoneUserInfoReceivedEventArgs>? _userInfoReceived;
    private EventHandler<PhoneFileReceivedEventArgs>? _fileReceived;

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

            _ = DeliverItemsAsync();
        }

        remove
        {
            lock (_lock)
            {
                _userInfoReceived -= value;
            }
        }
    }

    public event EventHandler<PhoneFileReceivedEventArgs>? FileReceived
    {
        add
        {
            lock (_lock)
            {
                _fileReceived += value;
            }

            _ = DeliverItemsAsync();
        }

        remove
        {
            lock (_lock)
            {
                _fileReceived -= value;
            }
        }
    }

    // Completes when the app has handled it, as DeliverItemsAsync.
    public Task DeliverMessageAsync(PhoneMessageReceivedEventArgs message)
    {
        return EnqueueAsync(async () =>
        {
            await events.RunHandlersAsync<IPhoneMessageHandler>(
                services,
                HandlerTime,
                $"{nameof(IPhoneMessageHandler)}.{nameof(IPhoneMessageHandler.OnMessageReceivedAsync)}",
                (handler, cancellationToken) => handler.OnMessageReceivedAsync(message, cancellationToken));
            events.Raise(MessageReceived, this, message);
        });
    }

    // The watch gives the latest one at each start of the app, and the handlers get each one once. Completes as DeliverMessageAsync.
    public Task DeliverContextAsync(IReadOnlyDictionary<string, string> context, Action raiseChanged)
    {
        return EnqueueAsync(async () =>
        {
            await HandleContextAsync(new Dictionary<string, string>(context));
            raiseChanged();
        });
    }

    // Keeps the user info until the app has handled it, since the platform gives it only once. Returns false when it couldn't be
    // written; it is delivered all the same.
    public bool AddUserInfo(string id, IReadOnlyDictionary<string, string> values)
    {
        return Add(new PhoneInboxItem(id, new Dictionary<string, string>(values), null));
    }

    // Where to put a file before AddFile. What is in front of the name keeps two files with the same one apart.
    public string CreateFilePath(string fileName)
    {
        Directory.CreateDirectory(folder);
        var name = Path.GetFileName(fileName);
        return Path.Combine(folder, $"{Guid.NewGuid():N}{FileNameSeparator}{(name.Length == 0 ? "file" : name)}");
    }

    public bool AddFile(string id, string path, IReadOnlyDictionary<string, string> metadata)
    {
        // Only the name: iOS moves the app's folder with each update of the app.
        return Add(new PhoneInboxItem(id, new Dictionary<string, string>(metadata), Path.GetFileName(path)));
    }

    public bool Contains(string id)
    {
        lock (_lock)
        {
            return LoadItems().Any(item => item.Id == id);
        }
    }

    // The user infos and files that nobody has handled yet, also from an earlier run of the app.
    public Task DeliverItemsAsync()
    {
        return EnqueueAsync(DeliverWaitingItemsAsync);
    }

    private async Task HandleContextAsync(Dictionary<string, string> context)
    {
        if (!HasHandlers<IPhoneMessageHandler>())
        {
            return;
        }

        var handled = _handledContext.Load().FirstOrDefault()?.Values;
        if (handled is not null && handled.Count == context.Count && !handled.Except(context).Any())
        {
            return;
        }

        var isHandled = await events.RunHandlersAsync<IPhoneMessageHandler>(
            services,
            HandlerTime,
            $"{nameof(IPhoneMessageHandler)}.{nameof(IPhoneMessageHandler.OnApplicationContextChangedAsync)}",
            (handler, cancellationToken) => handler.OnApplicationContextChangedAsync(context, cancellationToken));
        if (isHandled)
        {
            Save(_handledContext, [new PhoneInboxItem("", context, null)]);
        }
    }

    private bool HasHandlers<THandler>()
    {
        return services.GetRequiredService<IServiceProviderIsService>().IsService(typeof(THandler));
    }

    private async Task DeliverWaitingItemsAsync()
    {
        PhoneInboxItem[] waiting;
        lock (_lock)
        {
            waiting = [.. LoadItems().Where(item => !_failedItems.Contains(item.Id))];
        }

        foreach (var item in waiting)
        {
            if (item.FileName is null)
            {
                await DeliverAsync<IPhoneMessageHandler, PhoneUserInfoReceivedEventArgs>(
                    item,
                    _userInfoReceived,
                    new PhoneUserInfoReceivedEventArgs(item.Values),
                    (handler, cancellationToken) => handler.OnUserInfoReceivedAsync(item.Values, cancellationToken),
                    nameof(IPhoneMessageHandler.OnUserInfoReceivedAsync),
                    nameof(UserInfoReceived));
            }
            else
            {
                var name = item.FileName[(item.FileName.IndexOf(FileNameSeparator) + 1)..];
                var file = new PhoneFile(Path.Combine(folder, item.FileName), name, item.Values);
                await DeliverAsync<IPhoneFileHandler, PhoneFileReceivedEventArgs>(
                    item,
                    _fileReceived,
                    new PhoneFileReceivedEventArgs(file),
                    (handler, cancellationToken) => handler.OnFileReceivedAsync(file, cancellationToken),
                    nameof(IPhoneFileHandler.OnFileReceivedAsync),
                    nameof(FileReceived));
            }
        }
    }

    // Without a handler and a subscriber it goes on waiting.
    private async Task DeliverAsync<THandler, TEventArgs>(
        PhoneInboxItem item,
        EventHandler<TEventArgs>? subscribers,
        TEventArgs args,
        Func<THandler, CancellationToken, Task> call,
        string handlerName,
        string eventName)
        where THandler : class
    {
        if (subscribers is null && !HasHandlers<THandler>())
        {
            return;
        }

        var isHandled = await events.RunHandlersAsync(services, HandlerTime, $"{typeof(THandler).Name}.{handlerName}", call);
        if (!isHandled)
        {
            _failedItems.Add(item.Id);
            return;
        }

        events.Raise(subscribers, this, args, eventName);
        lock (_lock)
        {
            LoadItems().RemoveAll(other => other.Id == item.Id);
            SaveItems();
        }
    }

    private bool Add(PhoneInboxItem item)
    {
        lock (_lock)
        {
            var items = LoadItems();
            if (!items.Any(other => other.Id == item.Id))
            {
                items.Add(item);
            }

            return SaveItems();
        }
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

    private List<PhoneInboxItem> LoadItems()
    {
        return _items ??= _list.Load();
    }

    private bool SaveItems()
    {
        return Save(_list, _items!);
    }

    private bool Save(JsonListFile<PhoneInboxItem> file, List<PhoneInboxItem> items)
    {
        try
        {
            file.Save(items);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            events.ReportFailure(nameof(IPhoneMessaging), exception);
            return false;
        }
    }
}

// A user info, or a file with its metadata.
internal sealed record PhoneInboxItem(string Id, Dictionary<string, string> Values, string? FileName);

[JsonSerializable(typeof(List<PhoneInboxItem>))]
internal sealed partial class PhoneInboxJsonContext : JsonSerializerContext;
