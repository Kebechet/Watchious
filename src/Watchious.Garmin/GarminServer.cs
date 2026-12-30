using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;

namespace Watchious.Garmin;

/// <summary>Runs a Watchious app in the phone's app and shows it on a Garmin watch, which can't run C# itself.</summary>
/// <remarks>
/// <code>
/// var server = new GarminServer(WatchiousProgram.CreateWatchiousApp, new GarminServerOptions
/// {
///     PairedWatchesPath = Path.Combine(FileSystem.AppDataDirectory, "garmin-watches"),
/// });
/// server.PairingRequested += OnPairingRequested;
/// server.Start();
/// </code>
/// The Connect IQ app on the watch asks this server through Garmin's own phone app, which lets watches reach the phone's own address.
/// Each watch has an app of its own here, for as long as it asks.
/// </remarks>
public sealed class GarminServer : IAsyncDisposable
{
    /// <summary>The port, unless the options have another one.</summary>
    public const int DefaultPort = 47216;

    internal const string Path = "/watchious";

    // A request is a version and the id of a row.
    private const int MaxRequestBytes = 1024;

    private readonly Func<WatchiousApp> _createApp;
    private readonly GarminServerOptions _options;
    private readonly PairedWatches _paired;
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly Lock _lock = new();
    private readonly Dictionary<string, WatchSession> _sessions = [];
    private (string Key, string Code)? _pairing;
    private Task _listening = Task.CompletedTask;

    /// <summary>Creates the server, which Start starts.</summary>
    /// <param name="createApp">Creates the app, such as WatchiousProgram.CreateWatchiousApp.</param>
    /// <param name="options">Where it keeps the accepted watches, and how it serves them.</param>
    public GarminServer(Func<WatchiousApp> createApp, GarminServerOptions options)
    {
        ArgumentNullException.ThrowIfNull(createApp);
        ArgumentNullException.ThrowIfNull(options);
        _createApp = createApp;
        _options = options;
        _paired = new PairedWatches(options.PairedWatchesPath);
        // Windows allows only the name without administrator rights. The watch, and so a phone, uses the number.
        var host = OperatingSystem.IsWindows() ? "localhost" : "127.0.0.1";
        _listener.Prefixes.Add($"http://{host}:{options.Port}{Path}/");
    }

    /// <summary>
    /// A watch that the user hasn't accepted yet asks for the app, and only gets its code until then. Raised on any thread, and again
    /// with another code when a second watch has asked meanwhile.
    /// </summary>
    public event EventHandler<GarminPairingRequestedEventArgs>? PairingRequested;

    /// <summary>Starts to answer.</summary>
    /// <exception cref="HttpListenerException">The port is taken.</exception>
    public void Start()
    {
        _listener.Start();
        _listening = ListenAsync();
    }

    /// <summary>Stops, and closes the pages of all watches.</summary>
    /// <returns>A task that ends once they are closed.</returns>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync();
        _listener.Close();
        await _listening;
        WatchSession[] sessions;
        lock (_lock)
        {
            sessions = [.. _sessions.Values];
            _sessions.Clear();
        }

        foreach (var session in sessions)
        {
            await session.DisposeAsync();
        }

        _stopping.Dispose();
    }

    private async Task ListenAsync()
    {
        while (!_stopping.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await _listener.GetContextAsync();
            }
            catch (Exception exception) when (exception is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                // Closed by DisposeAsync.
                return;
            }

            _ = AnswerAsync(context);
        }
    }

    private async Task AnswerAsync(HttpListenerContext context)
    {
        // Except on Windows, .NET sends the headers of an answer that is aborted too, and without this they say 200:
        // https://github.com/dotnet/runtime/blob/release/10.0/src/libraries/System.Net.HttpListener/src/System/Net/Managed/HttpConnection.cs
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        HttpStatusCode status;
        byte[] body;
        try
        {
            (status, body) = await HandleAsync(context.Request);
        }
        catch (Exception exception) when (!IsConnectionLost(exception))
        {
            _options.Logger?.LogError(exception, "The Garmin watch got no answer.");
            (status, body) = (HttpStatusCode.InternalServerError, []);
        }
        catch
        {
            context.Response.Abort();
            return;
        }

        try
        {
            context.Response.StatusCode = (int)status;
            // Garmin's app reads the answer only with this type.
            context.Response.ContentType = "application/json";
            context.Response.ContentLength64 = body.Length;
            await context.Response.OutputStream.WriteAsync(body, _stopping.Token);
            context.Response.Close();
        }
        catch (Exception exception) when (IsConnectionLost(exception))
        {
            context.Response.Abort();
        }
    }

    // The watch asked for something else meanwhile, or the server stops.
    private static bool IsConnectionLost(Exception exception)
    {
        return exception is HttpListenerException or IOException or OperationCanceledException or ObjectDisposedException;
    }

    private async Task<(HttpStatusCode Status, byte[] Body)> HandleAsync(HttpListenerRequest request)
    {
        // A web page on the phone can't send this header here without asking first, which gets no answer that allows it.
        var key = request.Headers["Authorization"];
        if (request.HttpMethod != "POST" || !request.IsLocal || !PairedWatches.IsKey(key))
        {
            return (HttpStatusCode.Forbidden, []);
        }

        if (!_paired.Contains(key!))
        {
            return (HttpStatusCode.OK, JsonOf("code", AskUser(key!)));
        }

        var asked = await ReadAsync(request);
        if (asked is null)
        {
            return (HttpStatusCode.BadRequest, []);
        }

        var (version, selectedId) = asked.Value;
        var session = UseSession(key!);
        using var use = session.Usage;
        var (newVersion, screen) = await session.Session.WaitForScreenAsync(version, selectedId, _options.HoldTime, _stopping.Token);
        return (HttpStatusCode.OK, screen is null ? JsonOf("version", newVersion) : screen.ToJson(newVersion));
    }

    private async Task<(int Version, string? SelectedId)?> ReadAsync(HttpListenerRequest request)
    {
        var buffer = new byte[MaxRequestBytes];
        var length = await request.InputStream.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, _stopping.Token);
        try
        {
            using var json = JsonDocument.Parse(buffer.AsMemory(0, length));
            var version = json.RootElement.GetProperty("version").GetInt32();
            var hasSelected = json.RootElement.TryGetProperty("select", out var selected);
            return (version, hasSelected ? selected.GetString() : null);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    // The code is a random one and not made from the key, so that no other app can look for a key with the code of the user's watch.
    private string AskUser(string key)
    {
        string code;
        lock (_lock)
        {
            if (_pairing?.Key == key)
            {
                return _pairing.Value.Code;
            }

            code = RandomNumberGenerator.GetInt32(1_000_000).ToString("D6");
            _pairing = (key, code);
        }

        PairingRequested?.Invoke(this, new GarminPairingRequestedEventArgs(code, () => _paired.Add(key)));
        return code;
    }

    // Inside the lock, so that the session can't end between the two.
    private (GarminSession Session, IDisposable Usage) UseSession(string key)
    {
        lock (_lock)
        {
            // DisposeAsync has closed the sessions already, or will do it once it gets the lock.
            _stopping.Token.ThrowIfCancellationRequested();
            if (!_sessions.TryGetValue(key, out var session))
            {
                session = new WatchSession(CreateSession(), _options.SessionTimeout, ended => _ = CloseAsync(key, ended));
                _sessions.Add(key, session);
                session.Session.Start();
            }

            return (session.Session, session.Use());
        }
    }

    private GarminSession CreateSession()
    {
        using (WatchiousPlatform.ConfigureServices(services => _options.ConfigureServices?.Invoke(services)))
        {
            return new GarminSession(_createApp());
        }
    }

    private async Task CloseAsync(string key, WatchSession session)
    {
        lock (_lock)
        {
            // Asked for again just now, or closed by DisposeAsync.
            if (session.IsInUse || _sessions.GetValueOrDefault(key) != session)
            {
                return;
            }

            _sessions.Remove(key);
        }

        await session.DisposeAsync();
    }

    private static byte[] JsonOf(string name, object value)
    {
        var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            if (value is int number)
            {
                json.WriteNumber(name, number);
            }
            else
            {
                json.WriteString(name, (string)value);
            }

            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    // A session with the time since its watch asked last.
    private sealed class WatchSession : IAsyncDisposable
    {
        private readonly TimeSpan _timeout;
        private readonly Timer _timer;
        private int _uses;

        public WatchSession(GarminSession session, TimeSpan timeout, Action<WatchSession> onTimeout)
        {
            Session = session;
            _timeout = timeout;
            _timer = new Timer(_ => onTimeout(this));
        }

        public GarminSession Session { get; }

        public bool IsInUse => Volatile.Read(ref _uses) > 0;

        public IDisposable Use()
        {
            Interlocked.Increment(ref _uses);
            _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            return new Usage(this);
        }

        public async ValueTask DisposeAsync()
        {
            await _timer.DisposeAsync();
            await Session.DisposeAsync();
        }

        private void Release()
        {
            if (Interlocked.Decrement(ref _uses) == 0)
            {
                _timer.Change(_timeout, Timeout.InfiniteTimeSpan);
            }
        }

        private sealed class Usage(WatchSession session) : IDisposable
        {
            public void Dispose()
            {
                session.Release();
            }
        }
    }
}
