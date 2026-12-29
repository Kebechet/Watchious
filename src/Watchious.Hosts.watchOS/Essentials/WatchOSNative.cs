using System.Runtime.InteropServices;

namespace Watchious.Hosts.watchOS.Essentials;

// The watch APIs' C functions in the SwiftUI host (platforms/watchOS/Host/Essentials.swift). They are linked into
// the same executable, so they are P/Invoked from "__Internal", which .NET for iOS's NativeAOT build links
// directly. WatchKit is watch-only, so .NET for iOS has no bindings for it.
internal static unsafe partial class WatchOSNative
{
    public const int DeviceModel = 0;
    public const int DeviceSystemVersion = 1;
    public const int DeviceName = 2;

    // platforms/watchOS/Host/Log.swift: the level is Microsoft.Extensions.Logging's LogLevel.
    [LibraryImport("__Internal", EntryPoint = "watchious_log_write", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void LogWrite(int level, string category, string text);

    // 1 for an app built in Debug.
    [LibraryImport("__Internal", EntryPoint = "watchious_is_debug_build")]
    public static partial int IsDebugBuild();

    [LibraryImport("__Internal", EntryPoint = "watchious_haptics_play")]
    public static partial void HapticsPlay(int feedback);

    // Returns a UTF-8 string allocated with malloc; TakeString frees it.
    [LibraryImport("__Internal", EntryPoint = "watchious_device_string")]
    public static partial nint DeviceString(int field);

    // platforms/watchOS/Host/DeviceState.swift
    [LibraryImport("__Internal", EntryPoint = "watchious_device_state")]
    public static partial int DeviceState(WatchOSDeviceState state);

    // Turns the deviceState callback on or off for LowPowerMode and ThermalState.
    [LibraryImport("__Internal", EntryPoint = "watchious_device_state_observe")]
    public static partial void DeviceStateObserve(WatchOSDeviceState state, int isOn);

    [LibraryImport("__Internal", EntryPoint = "watchious_water_lock_enable")]
    public static partial void WaterLockEnable();

    // platforms/watchOS/Host/Links.swift
    [LibraryImport("__Internal", EntryPoint = "watchious_link_open", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void LinkOpen(string url);

    [LibraryImport("__Internal", EntryPoint = "watchious_link_offer_on_phone", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void LinkOfferOnPhone(string url);

    // platforms/watchOS/Host/AppServices.swift: 0 name, 1 bundle identifier, 2 version, 3 build, 10 the app data folder,
    // 11 the cache folder, 12 the app's bundle. A string to TakeString.
    [LibraryImport("__Internal", EntryPoint = "watchious_app_string")]
    public static partial nint AppString(int field);

    // 0 when done, 2 when the app's Info.plist declares no extended runtime session.
    [LibraryImport("__Internal", EntryPoint = "watchious_display_keep_on")]
    public static partial int DisplayKeepOn(int isOn);

    [LibraryImport("__Internal", EntryPoint = "watchious_accessibility_announce", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void AccessibilityAnnounce(string text);

    // platforms/watchOS/Host/Speech.swift: completes with 1 when spoken, 0 when stopped. A negative pitch, volume or rate keeps
    // the voice's own. otherAudio is an OtherAudio.
    [LibraryImport("__Internal", EntryPoint = "watchious_speech_speak", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void SpeechSpeak(string text, string? voice, string? language, float pitch, float volume, float rate, int otherAudio, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_speech_stop")]
    public static partial void SpeechStop();

    // One voice per line: its language, name and identifier, separated by tabs. A string to TakeString.
    [LibraryImport("__Internal", EntryPoint = "watchious_speech_voices")]
    public static partial nint SpeechVoices();

    // platforms/watchOS/Host/WebAuthentication.swift. Completes with 1 and the address that WebAuthenticationAnswer then gives, with 0
    // when the user closed the page, and else with -1 and what went wrong.
    [LibraryImport("__Internal", EntryPoint = "watchious_web_authentication_start", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void WebAuthenticationStart(string url, string scheme, string host, string path, int isEphemeral, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_web_authentication_stop")]
    public static partial void WebAuthenticationStop();

    // From strdup: TakeString frees it.
    [LibraryImport("__Internal", EntryPoint = "watchious_web_authentication_answer")]
    public static partial nint WebAuthenticationAnswer();

    // platforms/watchOS/Host/SpeechToText.swift: suggestions is a JSON array of texts. Completes with 1 for a text, which
    // SpeechToTextText then gives, 0 without one, and -1 when no page is on the screen.
    [LibraryImport("__Internal", EntryPoint = "watchious_speech_to_text_listen", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void SpeechToTextListen(string suggestions, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_speech_to_text_stop")]
    public static partial void SpeechToTextStop();

    // A string to TakeString.
    [LibraryImport("__Internal", EntryPoint = "watchious_speech_to_text_text")]
    public static partial nint SpeechToTextText();

    // Both take a WatchOSPermission, and complete with what WatchOSPermissionStatus reads.
    [LibraryImport("__Internal", EntryPoint = "watchious_permission_status")]
    public static partial void PermissionStatus(int permission, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_permission_request")]
    public static partial void PermissionRequest(int permission, int withCriticalAlerts, long token);

    // The screen's width and height in pixels, and the pixels of a point.
    [LibraryImport("__Internal", EntryPoint = "watchious_display_info")]
    public static partial void DisplayInfo(double* values);

    // 1 while an extended runtime session keeps the app on screen.
    [LibraryImport("__Internal", EntryPoint = "watchious_display_is_kept_on")]
    public static partial int DisplayIsKeptOn();

    // From 0 to 1, or -1 when unknown.
    [LibraryImport("__Internal", EntryPoint = "watchious_battery_level")]
    public static partial float BatteryLevel();

    // 0 unknown, 1 charging, 2 unplugged, 3 full.
    [LibraryImport("__Internal", EntryPoint = "watchious_battery_state")]
    public static partial int BatteryState();

    [LibraryImport("__Internal", EntryPoint = "watchious_preferences_get", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint PreferencesGet(string key);

    [LibraryImport("__Internal", EntryPoint = "watchious_preferences_set", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void PreferencesSet(string key, string value);

    [LibraryImport("__Internal", EntryPoint = "watchious_preferences_remove", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void PreferencesRemove(string key);

    [LibraryImport("__Internal", EntryPoint = "watchious_preferences_contains", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int PreferencesContains(string key);

    [LibraryImport("__Internal", EntryPoint = "watchious_preferences_clear")]
    public static partial void PreferencesClear();

    // platforms/watchOS/Host/EssentialsCallbacks.swift: completion (token, result), app state, dimming and the minute's tick while
    // dimmed, a change of the accessibility settings, a change of a device state (WatchOSDeviceState), position (token, 8 doubles), position failure (token, code), sensor reading (kind,
    // numbers and their count) and notification response (token, JSON), a notification that the app draws itself (its number, and JSON or null once it is gone), background refresh (token, or 0 when its time is up), the end of a transfer
    // (token, or 0, and JSON), and the runtime session (1 started, 2 expiring, 3 ended, and how it ended). WorkDone takes the tokens of
    // the responses, the refreshes and the transfers.
    [LibraryImport("__Internal", EntryPoint = "watchious_essentials_set_callbacks")]
    public static partial void EssentialsSetCallbacks(
        delegate* unmanaged<long, int, void> completion,
        delegate* unmanaged<int, void> appState,
        delegate* unmanaged<int, void> ambient,
        delegate* unmanaged<void> ambientTick,
        delegate* unmanaged<void> accessibilitySettings,
        delegate* unmanaged<int, void> deviceState,
        delegate* unmanaged<long, double*, void> location,
        delegate* unmanaged<long, int, void> locationFailed,
        delegate* unmanaged<int, double*, int, void> sensor,
        delegate* unmanaged<long, byte*, void> notificationResponse,
        delegate* unmanaged<long, byte*, void> notificationView,
        delegate* unmanaged<long, void> backgroundRefresh,
        delegate* unmanaged<long, byte*, void> transferFinished,
        delegate* unmanaged<int, int, void> session);

    // platforms/watchOS/Host/RuntimeSession.swift: a RuntimeSessionKind, or -1 when the app's Info.plist declares none.
    [LibraryImport("__Internal", EntryPoint = "watchious_session_kind")]
    public static partial int SessionKind();

    // Completes with 0 when it runs or is scheduled. startAt in seconds since 1970, or 0 for now.
    [LibraryImport("__Internal", EntryPoint = "watchious_session_start")]
    public static partial void SessionStart(long token, double startAt);

    [LibraryImport("__Internal", EntryPoint = "watchious_session_stop")]
    public static partial void SessionStop();

    [LibraryImport("__Internal", EntryPoint = "watchious_session_ring")]
    public static partial void SessionRing(int feedback, double intervalSeconds);

    // platforms/watchOS/Host/BackgroundTransfers.swift
    [LibraryImport("__Internal", EntryPoint = "watchious_transfers_start")]
    public static partial void TransfersStart();

    [LibraryImport("__Internal", EntryPoint = "watchious_transfers_enqueue", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void TransfersEnqueue(string json);

    // Not on the main thread. A string to TakeString.
    [LibraryImport("__Internal", EntryPoint = "watchious_transfers_pending")]
    public static partial nint TransfersPending();

    [LibraryImport("__Internal", EntryPoint = "watchious_transfers_cancel", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void TransfersCancel(string id);

    [LibraryImport("__Internal", EntryPoint = "watchious_work_done")]
    public static partial void WorkDone(long token);

    // Replaces the refresh asked for before.
    [LibraryImport("__Internal", EntryPoint = "watchious_background_request_refresh")]
    public static partial void BackgroundRequestRefresh(double delaySeconds);

    // 0 active, 1 inactive, 2 background, as Watchious.Essentials.AppState.
    [LibraryImport("__Internal", EntryPoint = "watchious_app_state")]
    public static partial int AppState();

    [LibraryImport("__Internal", EntryPoint = "watchious_is_luminance_reduced")]
    public static partial int IsLuminanceReduced();

    // The settings that are on: 1 less motion, 2 less transparency, 4 more contrast, 8 VoiceOver.
    [LibraryImport("__Internal", EntryPoint = "watchious_accessibility_settings")]
    public static partial int AccessibilitySettings();

    [LibraryImport("__Internal", EntryPoint = "watchious_secure_get", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint SecureGet(string key);

    // The Keychain's OSStatus: 0 when stored.
    [LibraryImport("__Internal", EntryPoint = "watchious_secure_set", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SecureSet(string key, string value);

    [LibraryImport("__Internal", EntryPoint = "watchious_secure_remove", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SecureRemove(string key);

    [LibraryImport("__Internal", EntryPoint = "watchious_secure_remove_all")]
    public static partial void SecureRemoveAll();

    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_set_categories", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void NotificationsSetCategories(string json);

    // The categories whose notifications the app draws itself, before SwiftUI asks for the app's scenes.
    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_set_views", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void NotificationsSetViews(string json);

    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_show", StringMarshalling = StringMarshalling.Utf8)]
    public static partial void NotificationsShow(string json, long token);

    // The app's own notifications that haven't come yet, a JSON array of what NotificationsShow got as its source. Waits for
    // watchOS, so not on the main thread. A string to TakeString.
    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_pending")]
    public static partial nint NotificationsPending();

    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_cancel")]
    public static partial void NotificationsCancel(int id);

    [LibraryImport("__Internal", EntryPoint = "watchious_notifications_cancel_all")]
    public static partial void NotificationsCancelAll();

    // 1 when location services are on, 0 when not, 2 when the host was built without location, for an app whose
    // Info.plist has no NSLocationWhenInUseUsageDescription.
    [LibraryImport("__Internal", EntryPoint = "watchious_location_is_supported")]
    public static partial int LocationIsSupported();

    // Core Location's desired accuracy in metres; -1 is the best it can.
    [LibraryImport("__Internal", EntryPoint = "watchious_location_request")]
    public static partial void LocationRequest(long token, double accuracy);

    [LibraryImport("__Internal", EntryPoint = "watchious_location_cancel")]
    public static partial void LocationCancel(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_location_can_run_in_background")]
    public static partial int LocationCanRunInBackground();

    [LibraryImport("__Internal", EntryPoint = "watchious_location_start")]
    public static partial void LocationStart(double accuracy, int inBackground);

    [LibraryImport("__Internal", EntryPoint = "watchious_location_stop")]
    public static partial void LocationStop();

    // Fills 8 doubles as a position update; 0 when there is no position yet.
    [LibraryImport("__Internal", EntryPoint = "watchious_location_last_known")]
    public static partial int LocationLastKnown(double* values);

    // 1 when the watch has it, 0 when not, 2 when the host was built without it (the compass without
    // NSLocationWhenInUseUsageDescription, the barometer without NSMotionUsageDescription in the app's Info.plist).
    [LibraryImport("__Internal", EntryPoint = "watchious_sensor_is_supported")]
    public static partial int SensorIsSupported(int kind);

    // 0 when started, 2 when the host was built without it.
    [LibraryImport("__Internal", EntryPoint = "watchious_sensor_start")]
    public static partial int SensorStart(int kind, double intervalSeconds);

    [LibraryImport("__Internal", EntryPoint = "watchious_sensor_stop")]
    public static partial void SensorStop(int kind);

    // A bit for each PedometerMetric.
    [LibraryImport("__Internal", EntryPoint = "watchious_pedometer_metrics")]
    public static partial int PedometerMetrics();

    // The value of the --watchious-inspector=<url> launch argument, or null; always null in a Release build.
    [LibraryImport("__Internal", EntryPoint = "watchious_inspector_url")]
    public static partial nint InspectorUrl();

    public static string? TakeString(nint utf8)
    {
        if (utf8 == 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(utf8);
        }
        finally
        {
            NativeMemory.Free((void*)utf8);
        }
    }
}
