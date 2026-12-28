using Android.App;
using Android.Content;

namespace Watchious.Glance.WearOS;

// The service that answers the watch faces is Java, in a process without .NET: WatchiousComplicationService.java.
internal sealed class WearOSComplicationSurface : IComplicationSurface
{
    // Not in a backup: what it shows belongs to this watch, and the app writes it again on the next one.
    private readonly ComplicationFiles _files = new(Path.Combine(Application.Context.NoBackupFilesDir!.AbsolutePath, "watchious", "complications"));

    public string? Read(string id)
    {
        return _files.Read(id);
    }

    public void Show(string id, string data)
    {
        _files.Write(id, data);
        using var update = new Intent();
        update.SetClassName(Application.Context, "com.kebechet.watchious.glance.WatchiousComplicationUpdates");
        update.PutExtra("service", $"com.kebechet.watchious.glance.Complication_{id}");
        // Not after the broadcasts for apps in the background.
        update.AddFlags(ActivityFlags.ReceiverForeground);
        Application.Context.SendBroadcast(update);
    }
}
