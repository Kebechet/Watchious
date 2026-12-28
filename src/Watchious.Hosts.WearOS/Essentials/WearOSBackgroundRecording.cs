using Android.App;
using Android.Content;
using Android.Runtime;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// For AudioRecorderOptions.Background of Watchious.Audio, in an app with WatchiousBackgroundRecording.
internal sealed class WearOSBackgroundRecording(Context context, IPermissions permissions, WatchiousTexts texts)
    : WearOSBackgroundUse(context, permissions, typeof(WatchiousRecordingService), "the recording"), IBackgroundRecording
{
    private readonly Context _context = context;

    public override int NotificationId => WearOSSessionNotifications.RecordingId;

    protected override Notification CreateNotification(string? text, string? route)
    {
        return WearOSSessionNotifications.CreateOngoingRecording(_context, texts, text, route);
    }
}

// Declared by Watchious.Sdk.BackgroundRecording.targets under this name.
[Register("com/kebechet/watchious/WatchiousRecordingService")]
internal sealed class WatchiousRecordingService : WatchiousBackgroundService
{
    protected override WearOSBackgroundUse? Use => WatchiousProcess.BackgroundRecording;
}
