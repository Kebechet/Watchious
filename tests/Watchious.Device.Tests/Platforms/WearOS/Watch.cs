using Android.App;
using Android.Content;
using Android.OS;
using Android.Util;
using Java.Security;

namespace Watchious.DeviceTests;

// What the tests need from the watch beyond Watchious's own services.
internal static class Watch
{
    private const string Tag = "WatchiousTests";

    public static bool CanAllowHealth => true;

    public static bool CanAllowMicrophone => true;

    public static bool CanDenyNotifications => true;

    public static void AddTests(DeviceTestRunner runner)
    {
        runner
            .Add<BackupRulesTests>()
            .Add<BackgroundLocationTests>()
            .Add<BackgroundRecordingTests>()
            .Add<AudioFocusTests>()
            .Add<TextToSpeechTests>()
            .Add<SpeechToTextTests>()
            .Add<WebAuthenticatorTests>()
            .Add<PlayStoreTests>()
            .Add<CredentialManagerTests>()
            .Add<HardwareButtonsTests>()
            .Add<WatchFaceTests>();
    }

    public static void Write(string line)
    {
        Log.Info(Tag, line);
    }

    // The emulator's sensors report all the time.
    public static IDisposable StartMotion()
    {
        return new MemoryStream();
    }

    public static Task AllowNotificationsAsync()
    {
        return Task.CompletedTask;
    }

    public static Task<IReadOnlyList<string>> GetShownNotificationsAsync()
    {
        // Newer versions of Android add a summary of their own as soon as an app has two.
        var shown = NotificationManager.FromContext(Application.Context)!.GetActiveNotifications()!
            .Select(notification => notification.Notification!)
            .Where(notification => !notification.Flags.HasFlag(NotificationFlags.GroupSummary));
        return Task.FromResult<IReadOnlyList<string>>([.. shown.Select(notification => notification.Extras!.GetString(Notification.ExtraTitle)!)]);
    }

    public static Task LeaveAppAsync()
    {
        var intent = new Intent(Application.Context, typeof(OtherActivity));
        intent.AddFlags(ActivityFlags.NewTask);
        Application.Context.StartActivity(intent);
        return Task.CompletedTask;
    }

    public static Task ReturnToAppAsync()
    {
        OtherActivity.Close();
        return Task.CompletedTask;
    }

    // An app can't dim the screen: run-device-tests.py does.
    public static void DimScreen()
    {
        Write("ASK dim");
    }

    public static void WakeScreen()
    {
        Write("ASK wake");
    }

    // By its number, from 1.
    public static void PressExtraButton(int number)
    {
        Write($"ASK stem{number}");
    }

    public static void LoseSecureStorageKey()
    {
        var keyStore = KeyStore.GetInstance("AndroidKeyStore")!;
        keyStore.Load(null);
        keyStore.DeleteEntry("watchious_secure_storage");
    }
}

// Covers the app.
[Activity(Theme = "@android:style/Theme.DeviceDefault")]
public class OtherActivity : Activity
{
    private static OtherActivity? _current;

    public static void Close()
    {
        _current?.Finish();
    }

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
    }

    protected override void OnDestroy()
    {
        // The next one may be there already.
        if (_current == this)
        {
            _current = null;
        }

        base.OnDestroy();
    }
}
