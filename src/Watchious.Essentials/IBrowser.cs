namespace Watchious.Essentials;

/// <summary>MAUI Essentials' IBrowser, for a page on the web.</summary>
public interface IBrowser
{
    /// <summary>Shows a web page on the watch.</summary>
    /// <param name="uri">The page.</param>
    /// <returns>
    /// False without a browser, which few Wear OS watches and no Apple Watch have: open the page with
    /// ILauncher.OpenOnPhoneAsync then.
    /// </returns>
    Task<bool> OpenAsync(Uri uri);
}
