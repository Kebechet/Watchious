using System.Security.Cryptography;
using System.Text.Json;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Maui.Health.Services;
using Plugin.Maui.WearableMessaging;
#if ANDROID
using Watchious.Samples.Phone.Platforms.Android;
#elif IOS
using Watchious.Samples.Phone.Platforms.iOS;
#endif

namespace Watchious.Samples.Phone;

// Everything Watchious.Messaging does, from the phone: reachability, a message, a message that waits for the watch's
// answer, the application context, user infos, files, an object as JSON, and answers to the watch's own questions. The Counter
// sample's Phone page is the other side. Its Account page shows whom "Sign the watch in" signed in. Its Workout page is the other side of the workouts: a finished one goes to Health Connect,
// and one that runs on an Apple Watch is live here.
public sealed class MainPage : ContentPage
{
    // Where Watchious.Messaging puts an object as JSON.
    private const string PayloadKey = "payload";

    private readonly IWearableMessaging _messaging;
#if ANDROID
    private readonly WatchWorkouts _watchWorkouts;
#elif IOS
    private readonly IHealthService _health;
    private MirroredWorkout? _watchWorkout;
#endif
    private readonly Label _status = new() { Text = "Not checked yet" };
    private readonly VerticalStackLayout _log = new() { Spacing = 4 };
    private int _contextUpdates;
    private int _transfers;
    private bool _hasRunLaunchActions;

    public MainPage(IWearableMessaging messaging, IServiceProvider services)
    {
        _messaging = messaging;
#if ANDROID
        _watchWorkouts = services.GetRequiredService<WatchWorkouts>();
#elif IOS
        _health = services.GetRequiredService<IHealthService>();
#endif
        Title = "Watchious Phone";
        Content = new ScrollView
        {
            Content = new VerticalStackLayout
            {
                Padding = 16,
                Spacing = 8,
                Children =
                {
                    _status,
                    CreateButton("Check the watch", CheckAsync),
                    CreateButton("Send hello", SendAsync),
                    CreateButton("Ask the watch", AskAsync),
                    CreateButton("Update the context", UpdateContextAsync),
                    CreateButton("Transfer an info", TransferAsync),
                    CreateButton("Break on the watch", StartBreakAsync),
                    CreateButton("Send a workout", SendWorkoutAsync),
                    CreateButton("Transfer 1 MB", TransferFileAsync),
                    CreateButton("Sign the watch in", SignWatchInAsync),
#if ANDROID
                    CreateButton("Allow Health Connect", AllowWorkoutsAsync),
#elif IOS
                    CreateButton("Allow workouts", AllowWorkoutsAsync),
                    CreateButton("Pause or resume the watch's workout", PauseOrResumeWorkoutAsync),
                    CreateButton("End the watch's workout", EndWorkoutAsync),
#endif
                    new Label { Text = "Log", FontAttributes = FontAttributes.Bold },
                    _log,
                },
            },
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _messaging.MessageReceived += OnMessageReceived;
        _messaging.ApplicationContextChanged += OnApplicationContextChanged;
        _messaging.UserInfoReceived += OnUserInfoReceived;
        _messaging.FileTransferCompleted += OnFileTransferCompleted;
#if IOS
        _health.MirroredWorkouts.Started += OnWatchWorkoutStarted;
        Follow(_health.MirroredWorkouts.Current);
#endif
        // The plugin starts listening on Android with its first call.
        await RunAsync(CheckAsync);
        if (!_hasRunLaunchActions)
        {
            _hasRunLaunchActions = true;
            await RunLaunchActionsAsync();
        }
    }

    protected override void OnDisappearing()
    {
        _messaging.MessageReceived -= OnMessageReceived;
        _messaging.ApplicationContextChanged -= OnApplicationContextChanged;
        _messaging.UserInfoReceived -= OnUserInfoReceived;
        _messaging.FileTransferCompleted -= OnFileTransferCompleted;
#if IOS
        _health.MirroredWorkouts.Started -= OnWatchWorkoutStarted;
        Follow(null);
#endif
        base.OnDisappearing();
    }

    private async Task CheckAsync()
    {
        var isReachable = await _messaging.IsWearableReachable();
        var isInstalled = await _messaging.IsWearableAppInstalled();
        _status.Text = $"Watch reachable: {isReachable}, watch app installed: {isInstalled}";
        Log(_status.Text);
    }

    // For tests on real devices with no one at the phone: --watchious-phone=check,hello,ask,context,info,break,workout,file,allow presses
    // those buttons at start, and the log also goes to the console (xcrun devicectl device process launch --console).
    private async Task RunLaunchActionsAsync()
    {
        const string prefix = "--watchious-phone=";
        var argument = LaunchArguments().FirstOrDefault(candidate => candidate.StartsWith(prefix, StringComparison.Ordinal));
        if (argument is null)
        {
            return;
        }

        foreach (var action in argument[prefix.Length..].Split(','))
        {
            Func<Task>? step = action switch
            {
                "check" => CheckAsync,
                "hello" => SendAsync,
                "ask" => AskAsync,
                "context" => UpdateContextAsync,
                "info" => TransferAsync,
                "break" => StartBreakAsync,
                "workout" => SendWorkoutAsync,
                "file" => TransferFileAsync,
                "allow" => AllowWorkoutsAsync,
                _ => null,
            };
            if (step is null)
            {
                Log($"Unknown action {action}");
                continue;
            }

            await RunAsync(step);
            await Task.Delay(TimeSpan.FromSeconds(1));
        }
    }

    // .NET for iOS leaves the arguments of a launch (xcrun devicectl device process launch ... <bundle id> <arguments>)
    // out of Environment.GetCommandLineArgs(); NSProcessInfo has them.
    private static IEnumerable<string> LaunchArguments()
    {
#if IOS
        return Foundation.NSProcessInfo.ProcessInfo.Arguments;
#else
        return Environment.GetCommandLineArgs();
#endif
    }

    private Task SendAsync()
    {
        return SendAsync(new Dictionary<string, string> { ["text"] = "Hello from the phone" }, "hello");
    }

    private async Task SendAsync(Dictionary<string, string> message, string name)
    {
        var sending = _messaging.SendMessageAsync(message);
        if (OperatingSystem.IsIOS())
        {
            // Temporary workaround: on iOS, Plugin.Maui.WearableMessaging 0.6.5 completes this task only when sending
            // fails, so awaiting a delivered message never returns. Await it again, as on Android, once the package
            // contains https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging/pull/6
            // (https://github.com/Kebechet/Watchious/issues/34).
            _ = sending.ContinueWith(LogFailedSend, TaskContinuationOptions.OnlyOnFaulted);
        }
        else
        {
            await sending;
        }

        Log($"Sent {name}");
    }

    private void LogFailedSend(Task sending)
    {
        var exception = sending.Exception?.GetBaseException();
        Log($"{exception?.GetType().Name}: {exception?.Message}");
    }

    private async Task AskAsync()
    {
        var answer = await _messaging.SendMessageWithReplyAsync(
            new Dictionary<string, string> { ["question"] = "How are you?" },
            TimeSpan.FromSeconds(10));
        Log($"Watch answered: {Describe(answer)}");
    }

    private async Task UpdateContextAsync()
    {
        _contextUpdates++;
        await _messaging.UpdateApplicationContextAsync(new Dictionary<string, object>
        {
            ["from"] = "phone",
            ["update"] = _contextUpdates.ToString(),
        });
        Log($"Context update {_contextUpdates} sent");
    }

    private async Task TransferAsync()
    {
        _transfers++;
        await _messaging.TransferUserInfoAsync(new Dictionary<string, object> { ["plan"] = $"Plan {_transfers}", ["sets"] = 4 });
        Log($"Info {_transfers} on its way");
    }

    // Five minutes, which the watch counts down on its watch face with the app closed (BreakFromAfar.cs in the Counter sample).
    private async Task StartBreakAsync()
    {
        const string key = "break";
        var end = DateTimeOffset.UtcNow.AddMinutes(5).ToString("O");
#if IOS
        if (WatchFaceTransfer.TrySend(key, end))
        {
            Log("Break on its way to the watch face");
            return;
        }

#endif
        await _messaging.TransferUserInfoAsync(new Dictionary<string, object> { [key] = end });
        Log("Break on its way");
    }

    // The watch reads "payload" with TryGetPayload.
    private Task SendWorkoutAsync()
    {
        var start = DateTimeOffset.Now.AddMinutes(-45);
        var workout = new WorkoutDto
        {
            Id = Guid.NewGuid().ToString(),
            DataSdk = OperatingSystem.IsAndroid() ? HealthDataSdk.GoogleHealthConnect : HealthDataSdk.AppleHealthKit,
            Timestamp = start,
            ActivityType = ActivityType.Cycling,
            Title = "Phone ride",
            StartTime = start,
            EndTime = start.AddMinutes(45),
        };
        return SendAsync(new Dictionary<string, string> { [PayloadKey] = JsonSerializer.Serialize(workout) }, "workout");
    }

    private async Task TransferFileAsync()
    {
        var content = RandomNumberGenerator.GetBytes(1024 * 1024);
        var filePath = Path.Combine(FileSystem.CacheDirectory, "phone.bin");
        await File.WriteAllBytesAsync(filePath, content);
        await _messaging.TransferFileAsync(filePath, new Dictionary<string, object> { ["from"] = "phone" });
        Log($"File {Checksum(content)} on its way");
    }

    // A transfer rather than a message, so that it also reaches a watch app that is closed, and rather than the application
    // context, which would keep the tokens on both devices.
    private async Task SignWatchInAsync()
    {
        var tokens = await WatchSignIn.GetTokensAsync();
        await _messaging.TransferUserInfoAsync(new Dictionary<string, object> { [PayloadKey] = tokens });
        Log("Tokens on their way to the watch");
    }

#if ANDROID
    private async Task AllowWorkoutsAsync()
    {
        Log(await _watchWorkouts.AllowAsync());
    }
#elif IOS
    private async Task AllowWorkoutsAsync()
    {
        // Without this the watch can't share its workout.
        var result = await _health.RequestPermission(new HealthPermissionDto { HealthDataType = HealthDataType.ExerciseSession, PermissionType = PermissionType.Write });
        Log(result.IsSuccess ? "Workouts allowed" : $"Not allowed: {result.Error}");
    }

    private Task PauseOrResumeWorkoutAsync()
    {
        if (_watchWorkout?.State == WorkoutSessionState.Running)
        {
            _watchWorkout.Pause();
        }
        else
        {
            _watchWorkout?.Resume();
        }

        return Task.CompletedTask;
    }

    private Task EndWorkoutAsync()
    {
        _watchWorkout?.End();
        return Task.CompletedTask;
    }

    // The workout that runs on the Apple Watch: WorkoutOptions.MirrorToPhone there. The watch saves it, and it comes to the iPhone's
    // Health app by itself. Its events come on any thread.
    private void OnWatchWorkoutStarted(object? sender, MirroredWorkout workout)
    {
        Follow(workout);
        Log($"{workout.ActivityType} started on the watch");
    }

    private void Follow(MirroredWorkout? workout)
    {
        if (_watchWorkout is not null)
        {
            _watchWorkout.StateChanged -= OnWatchWorkoutStateChanged;
            _watchWorkout.DataReceived -= OnWatchWorkoutDataReceived;
            _watchWorkout.Disconnected -= OnWatchWorkoutDisconnected;
        }

        _watchWorkout = workout;
        if (_watchWorkout is not null)
        {
            _watchWorkout.StateChanged += OnWatchWorkoutStateChanged;
            _watchWorkout.DataReceived += OnWatchWorkoutDataReceived;
            _watchWorkout.Disconnected += OnWatchWorkoutDisconnected;
        }
    }

    private void OnWatchWorkoutStateChanged(object? sender, EventArgs args)
    {
        Log($"Watch workout: {((MirroredWorkout)sender!).State}");
    }

    private void OnWatchWorkoutDataReceived(object? sender, byte[] data)
    {
        var metrics = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(data)!;
        Log($"Watch workout: {string.Join(", ", metrics.Where(metric => metric.Key != "workoutId").Select(metric => $"{metric.Key} {metric.Value}"))}");
    }

    private void OnWatchWorkoutDisconnected(object? sender, EventArgs args)
    {
        Log("Watch workout: no longer connected");
    }
#endif

    // The plugin raises this for a file from the watch, and on iOS also when one of this app's own has arrived there.
    private void OnFileTransferCompleted(object? sender, FileTransferCompletedEventArgs args)
    {
#if ANDROID
        // The plugin 0.6.5 doesn't store the file, so FilePath is of a file that isn't there:
        // https://github.com/Clinical-Support-Systems/Plugin.Maui.WearableMessaging/blob/v0.6.5/src/Plugin.Maui.WearableMessaging/Platforms/Android/WearableMessagingImplementation.cs
        _ = RunAsync(async () =>
        {
            foreach (var (name, content) in await WatchFiles.TakeAsync())
            {
                Log($"Watch file {name}: {content.Length} bytes {Checksum(content)}");
            }
        });
#else
        _ = RunAsync(async () =>
        {
            if (!args.Success)
            {
                Log($"File failed: {args.ErrorMessage}");
                return;
            }

            var content = await File.ReadAllBytesAsync(args.FilePath);
            Log($"File {Path.GetFileName(args.FilePath)}: {content.Length} bytes {Checksum(content)}");
        });
#endif
    }

    private static string Checksum(byte[] content)
    {
        return Convert.ToHexString(SHA256.HashData(content))[..8];
    }

    // An iPhone answers through WatchConnectivity's reply handler. The plugin has none on Android, where the answer is a
    // message of its own whose "_replyToId" is the question's "_requestId".
    private void OnMessageReceived(object? sender, MessageReceivedEventArgs args)
    {
        if (args.Data.TryGetValue(PayloadKey, out var json))
        {
            var workout = JsonSerializer.Deserialize<WorkoutDto>(json)!;
            Log($"Watch workout: {workout.Title}, {workout.ActivityType}, {workout.DurationSeconds / 60} min");
            return;
        }

        Log($"Watch says: {Describe(args.Data)}");
        if (args.ReplyHandler is not null)
        {
            args.ReplyHandler(new Dictionary<string, string> { ["answer"] = "Fine, says the iPhone" });
            return;
        }

        if (args.Data.TryGetValue("_requestId", out var requestId))
        {
            _ = RunAsync(() => _messaging.SendMessageAsync(new Dictionary<string, string>
            {
                ["_replyToId"] = requestId,
                ["answer"] = "Fine, says the Android phone",
            }));
        }
    }

    private void OnApplicationContextChanged(object? sender, ApplicationContextChangedEventArgs args)
    {
        Log($"Watch context: {string.Join(", ", args.Context.Select(pair => $"{pair.Key}={pair.Value}"))}");
    }

    private void OnUserInfoReceived(object? sender, UserInfoReceivedEventArgs args)
    {
        Log($"Watch info: {string.Join(", ", args.UserInfo.Select(pair => $"{pair.Key}={pair.Value}"))}");
    }

    private Button CreateButton(string text, Func<Task> action)
    {
        return new Button { Text = text, Command = new Command(() => _ = RunAsync(action)) };
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            Log($"{exception.GetType().Name}: {exception.Message}");
        }
    }

    private void Log(string text)
    {
        Console.WriteLine($"[Watchious Phone] {text}");
        MainThread.BeginInvokeOnMainThread(() =>
            _log.Insert(0, new Label { Text = $"{DateTime.Now:HH:mm:ss} {text}" }));
    }

    private static string Describe(IReadOnlyDictionary<string, string> message)
    {
        return string.Join(", ", message.Select(pair => $"{pair.Key}={pair.Value}"));
    }
}
