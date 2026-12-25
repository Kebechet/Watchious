using Android.Content;
using Android.Content.PM;
using AndroidX.Wear.Remote.Interactions;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSLauncher(Context context, ILogger<WearOSLauncher> logger) : ILauncher
{
    // Takes many links, only to tell the user that the watch has no app for them.
    private const string StubsPackage = "com.google.android.wearable.frameworkpackagestubs";

    // Sends web pages to the phone.
    private const string PhonePackage = "com.google.android.wearable.app";

    private static readonly TimeSpan PhoneTimeout = TimeSpan.FromSeconds(15);

    private readonly Lazy<RemoteActivityHelper> _phone = new(() => new RemoteActivityHelper(context, context.MainExecutor!));

    public Task<bool> CanOpenAsync(Uri uri)
    {
        Link.ThrowIfRelative(uri);
        using var intent = CreateIntent(uri);
        var hasApp = FindPackages(context, intent).Any(package => package != StubsPackage && package != PhonePackage);
        return Task.FromResult(hasApp || (Link.IsWebPage(uri) && WearOSBrowser.Find(context) is not null));
    }

    public Task<bool> OpenAsync(Uri uri)
    {
        Link.ThrowIfRelative(uri);
        using var intent = CreateIntent(uri);

        // None at all can also be an app that Android doesn't let this one see, so it is tried.
        var packages = FindPackages(context, intent);
        var isStub = packages.Count > 0 && packages.All(package => package == StubsPackage);
        var isOpened = !isStub && TryStart(context, intent);

        // Android prefers the app that sends web pages to the phone to the watch's browser.
        return Task.FromResult(isOpened || (Link.IsWebPage(uri) && WearOSBrowser.TryOpen(context, uri)));
    }

    public async Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri)
    {
        Link.ThrowIfRelative(uri);
        using var intent = CreateIntent(uri).AddCategory(Intent.CategoryBrowsable)!;
        try
        {
            using var future = _phone.Value.StartRemoteActivity(intent);
            var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            future.AddListener(new Java.Lang.Runnable(completion.SetResult), context.MainExecutor!);
            await completion.Task.WaitAsync(PhoneTimeout);
            future.Get();
            return OpenOnPhoneResult.Opened;
        }
        catch (Exception exception) when (exception is TimeoutException or Java.Util.Concurrent.ExecutionException)
        {
            logger.LogWarning("The phone didn't open {Uri}: {Reason}", uri, exception.Message);
            return OpenOnPhoneResult.Failed;
        }
    }

    public static bool TryStart(Context context, Intent intent)
    {
        try
        {
            context.StartActivity(intent.AddFlags(ActivityFlags.NewTask));
            return true;
        }
        // The second one: the watch's own app for web pages, which sends them to the phone, takes them only from the system.
        catch (Exception exception) when (exception is ActivityNotFoundException or Java.Lang.SecurityException)
        {
            return false;
        }
    }

    public static Intent CreateIntent(Uri uri)
    {
        return new Intent(Intent.ActionView, Android.Net.Uri.Parse(uri.AbsoluteUri));
    }

    public static IReadOnlyList<string> FindPackages(Context context, Intent intent)
    {
        var activities = OperatingSystem.IsAndroidVersionAtLeast(33)
            ? context.PackageManager!.QueryIntentActivities(intent, PackageManager.ResolveInfoFlags.Of((long)PackageInfoFlags.MatchDefaultOnly))
            : context.PackageManager!.QueryIntentActivities(intent, PackageInfoFlags.MatchDefaultOnly);
        return activities.Select(activity => activity.ActivityInfo!.PackageName!).Distinct().ToList();
    }
}

internal sealed class WearOSBrowser(Context context) : IBrowser
{
    public Task<bool> OpenAsync(Uri uri)
    {
        Link.ThrowIfNoWebPage(uri);
        return Task.FromResult(TryOpen(context, uri));
    }

    public static bool TryOpen(Context context, Uri uri)
    {
        var browser = Find(context);
        if (browser is null)
        {
            return false;
        }

        using var intent = WearOSLauncher.CreateIntent(uri).SetPackage(browser)!;
        return WearOSLauncher.TryStart(context, intent);
    }

    public static string? Find(Context context)
    {
        using var browsers = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryAppBrowser)!;
        return WearOSLauncher.FindPackages(context, browsers).FirstOrDefault();
    }
}
