using Android.App;
using Android.Content;
using AndroidX.Wear.WatchFace.Complications.Datasource;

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
        using var service = new ComponentName(Application.Context, $"com.kebechet.watchious.glance.Complication_{id}");
        IComplicationDataSourceUpdateRequester.Create(Application.Context, service).RequestUpdateAll();
    }
}
