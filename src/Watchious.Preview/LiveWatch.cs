using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;
using Watchious.Essentials;
using Watchious.Hosts.WearOS.Essentials;

namespace Watchious.Preview;

// The watch that a live host runs on, for what the app has it do. Each call is a message {"call": "haptics.play", "arguments": {...}}
// to the live host (WatchiousLive.cs), which does it with the watch's own API: LiveWatch.kt and LiveWatch.swift. A call with an "id" is a
// question. What the watch says is a message {"watch": {...}}: {"answer": <id>, "result": ...}, or an "error" in place of the result;
// {"readings": {"Accelerometer": [0, 0, 1]}}, each sensor's latest; {"location": {...}} and {"locationFailed": "PositionUnavailable"};
// {"notificationResponse": {...}}, what the user did with a notification.
// Features are the sensors that the watch has, "Location" and "Gps", "Notifications", and the permissions that it can ask the user for:
// Android's names, and on an Apple Watch those of LiveWatchOSPermissions.
internal sealed class LiveWatch(IEnumerable<string>? features = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly HashSet<string> _features = [.. features ?? []];
    // A run of the app that ends leaves its own unanswered. They go with this watch, which is the run's too.
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _questions = new();
    private readonly ConcurrentDictionary<string, Listening> _sensors = new();
    private volatile LivePositions? _positions;
    private long _lastQuestion;

    // As JSON.
    public event Action<byte[]>? Called;

    // The page that a tap opens comes in a message of its own, as from a watch host.
    public event Action<NotificationResponse>? NotificationAnswered;

    public bool Has(string feature)
    {
        return _features.Contains(feature);
    }

    // Wear OS has no effect for a meaning, so it gets the vibration too.
    public void PlayHaptic(HapticFeedback feedback)
    {
        var pattern = HapticPattern.Of(feedback);
        Call("haptics.play", new
        {
            feedback = (int)feedback,
            steps = pattern.Steps.Select(step => new { primitive = (int)step.Primitive, delay = step.Delay }),
            rhythm = pattern.Rhythm,
        });
    }

    public void Vibrate(TimeSpan duration)
    {
        Call("vibration.start", new { milliseconds = (long)duration.TotalMilliseconds });
    }

    public void StopVibrating()
    {
        Call("vibration.stop");
    }

    public void KeepScreenOn(bool isOn)
    {
        Call("screen.keepOn", new { isOn });
    }

    // From now on the app needs to know when the screen dims. Wear OS 5 and older leave an app there that doesn't ask.
    public void ObserveAmbient()
    {
        Call("ambient.observe");
    }

    public void Announce(string text)
    {
        Call("screenReader.announce", new { text });
    }

    public void ShowAppSettings()
    {
        Call("app.showSettings");
    }

    // Until it is disposed. The numbers are as SensorNumbers.cs and WatchOSSensors.cs read them.
    public IDisposable ReadSensor(string sensor, SensorSpeed speed, Action<double[]> read)
    {
        var listening = new Listening(read, stopped =>
        {
            if (_sensors.TryRemove(new KeyValuePair<string, Listening>(sensor, stopped)))
            {
                Call("sensors.stop", new { sensor });
            }
        });
        _sensors[sensor] = listening;
        Call("sensors.start", new { sensor, speed = speed.ToString() });
        return listening;
    }

    // Null when the watch finds no position in time.
    public async Task<Location?> GetLocationAsync(GeolocationRequest request, CancellationToken cancellationToken)
    {
        var id = Interlocked.Increment(ref _lastQuestion);
        try
        {
            var answer = await AskAsync(id, "location.get", new { accuracy = request.DesiredAccuracy.ToString() })
                .WaitAsync(request.Timeout, cancellationToken);
            return answer.Deserialize<Location>(JsonOptions);
        }
        catch (Exception exception) when (exception is TimeoutException or OperationCanceledException)
        {
            _questions.TryRemove(id, out _);
            Call("location.cancel", new { id });
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<Location?> GetLastKnownLocationAsync()
    {
        var answer = await AskAsync("location.last");
        return answer.Deserialize<Location>(JsonOptions);
    }

    // Until it is disposed. The timeout is for a watch that doesn't say when it finds no position any more.
    public LivePositions ListenToPositions(
        GeolocationListeningRequest request, PositionTimeout? timeout, Action<Location> changed, Action<GeolocationError> failed)
    {
        var positions = new LivePositions(timeout, changed, failed, stopped =>
        {
            if (Interlocked.CompareExchange(ref _positions, null, stopped) == stopped)
            {
                Call("location.stop");
            }
        });
        _positions = positions;
        positions.IsStarted = ReadIsStartedAsync();
        return positions;

        async Task<bool> ReadIsStartedAsync()
        {
            var answer = await AskAsync("location.start", new
            {
                accuracy = request.DesiredAccuracy.ToString(),
                minimumTime = (long)request.MinimumTime.TotalMilliseconds,
                maximumDelay = (long)request.MaximumDelay.TotalMilliseconds,
            });
            return answer.GetBoolean();
        }
    }

    public Task<JsonElement> AskAsync(string api, object? arguments = null)
    {
        return AskAsync(Interlocked.Increment(ref _lastQuestion), api, arguments);
    }

    public void Call(string api, object? arguments = null)
    {
        Send(new { call = api, arguments });
    }

    // The value of "watch" in the live host's message. The app's handlers run in here.
    public void Receive(JsonElement message)
    {
        if (message.TryGetProperty("answer", out var id))
        {
            Answer(id.GetInt64(), message);
        }
        else if (message.TryGetProperty("readings", out var readings))
        {
            foreach (var reading in readings.EnumerateObject())
            {
                if (_sensors.TryGetValue(reading.Name, out var listening))
                {
                    listening.Read([.. reading.Value.EnumerateArray().Select(number => number.ValueKind == JsonValueKind.Null ? double.NaN : number.GetDouble())]);
                }
            }
        }
        else if (message.TryGetProperty("location", out var value))
        {
            var location = value.Deserialize<Location>(JsonOptions);
            if (location is not null)
            {
                _positions?.OnChanged(location);
            }
        }
        else if (message.TryGetProperty("locationFailed", out var error))
        {
            _positions?.OnFailed(error.Deserialize<GeolocationError>(JsonOptions));
        }
        else if (message.TryGetProperty("notificationResponse", out var answer))
        {
            var response = answer.Deserialize<NotificationResponse>(JsonOptions);
            if (response is not null)
            {
                NotificationAnswered?.Invoke(response);
            }
        }
    }

    private void Answer(long id, JsonElement message)
    {
        if (!_questions.TryRemove(id, out var question))
        {
            return;
        }

        if (message.TryGetProperty("error", out var error))
        {
            question.TrySetException(new PermissionException(error.GetString() ?? ""));
            return;
        }

        question.TrySetResult(message.GetProperty("result"));
    }

    private Task<JsonElement> AskAsync(long id, string api, object? arguments)
    {
        var question = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        _questions[id] = question;
        Send(new { call = api, id, arguments });
        return question.Task;
    }

    private void Send(object message)
    {
        Called?.Invoke(JsonSerializer.SerializeToUtf8Bytes(message));
    }

    private sealed class Listening(Action<double[]> read, Action<Listening> stopped) : IDisposable
    {
        public Action<double[]> Read => read;

        public void Dispose()
        {
            stopped(this);
        }
    }
}

internal sealed class LivePositions(
    PositionTimeout? timeout, Action<Location> changed, Action<GeolocationError> failed, Action<LivePositions> stopped) : IDisposable
{
    // False when the watch has nothing that finds a position. Fails when it needs a permission that the user didn't give.
    public Task<bool> IsStarted { get; set; } = Task.FromResult(true);

    public void OnChanged(Location location)
    {
        timeout?.Restart();
        changed(location);
    }

    public void OnFailed(GeolocationError error)
    {
        timeout?.Stop();
        failed(error);
    }

    public void Dispose()
    {
        timeout?.Dispose();
        stopped(this);
    }
}
