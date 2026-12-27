using Android.App;
using Android.Content;

namespace Watchious.Glance.WearOS;

// The services that answer the watch faces and draw the Tiles are in a process without .NET: WatchiousComplicationService.java and
// WatchiousCardService.kt.
internal sealed class WearOSGlanceSurface(string kind) : IGlanceSurface
{
    private readonly string _kind = kind;
    // Not in a backup: what it shows belongs to this watch, and the app writes it again on the next one.
    private readonly GlanceFiles _files = new(Path.Combine(Application.Context.NoBackupFilesDir!.AbsolutePath, "watchious", kind));

    public string? Read(string id)
    {
        return _files.Read(id);
    }

    public void Show(string id, string data)
    {
        _files.Write(id, data);
        using var update = new Intent();
        update.SetClassName(Application.Context, "com.kebechet.watchious.glance.WatchiousGlanceUpdates");
        update.PutExtra("kind", _kind);
        update.PutExtra("id", id);
        // Not after the broadcasts for apps in the background.
        update.AddFlags(ActivityFlags.ReceiverForeground);
        Application.Context.SendBroadcast(update);
    }
}
