namespace Watchious.Essentials;

public interface IBrowser
{
    // Shows a web page on the watch. False without a browser, which few Wear OS watches and no Apple Watch have: open the page
    // with ILauncher.OpenOnPhoneAsync then.
    Task<bool> OpenAsync(Uri uri);
}
