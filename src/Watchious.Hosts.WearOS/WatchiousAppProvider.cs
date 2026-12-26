using System.ComponentModel;
using Android.Content;
using Android.Database;
using Watchious.Hosting;

namespace Watchious.Hosts.WearOS;

/// <summary>Creates the app when Android starts its process.</summary>
/// <remarks>
/// Android creates an app's content providers when its process starts, before anything else in it runs, so this one, which
/// provides no content, creates the app (as Firebase starts itself). Watchious.Sdk generates the app's own class of it, with
/// its WatchiousAppFactory.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public abstract class WatchiousAppProvider : ContentProvider
{
    /// <summary>Creates the app.</summary>
    /// <returns>The app.</returns>
    protected abstract WatchiousApp CreateWatchiousApp();

    /// <inheritdoc />
    public override bool OnCreate()
    {
        WatchiousProcess.CreateApp(CreateWatchiousApp);
        return true;
    }

    /// <inheritdoc />
    public override ICursor? Query(Android.Net.Uri uri, string[]? projection, string? selection, string[]? selectionArgs, string? sortOrder)
    {
        return null;
    }

    /// <inheritdoc />
    public override string? GetType(Android.Net.Uri uri)
    {
        return null;
    }

    /// <inheritdoc />
    public override Android.Net.Uri? Insert(Android.Net.Uri uri, ContentValues? values)
    {
        return null;
    }

    /// <inheritdoc />
    public override int Delete(Android.Net.Uri uri, string? selection, string[]? selectionArgs)
    {
        return 0;
    }

    /// <inheritdoc />
    public override int Update(Android.Net.Uri uri, ContentValues? values, string? selection, string[]? selectionArgs)
    {
        return 0;
    }
}
