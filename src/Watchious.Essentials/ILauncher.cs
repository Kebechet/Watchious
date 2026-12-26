namespace Watchious.Essentials;

/// <summary>Opens links in another app of the watch, or on the phone, where most of them belong.</summary>
public interface ILauncher
{
    /// <summary>Whether an app on the watch opens such a link.</summary>
    /// <remarks>
    /// An Apple Watch: only tel: and sms:. Wear OS: for a scheme of your own or of another app, name it in the &lt;queries&gt;
    /// of Platforms/WearOS/AndroidManifest.xml, else Android always says no.
    /// </remarks>
    /// <param name="uri">The link.</param>
    /// <returns>True when an app does.</returns>
    Task<bool> CanOpenAsync(Uri uri);

    /// <summary>Opens a link on the watch.</summary>
    /// <remarks>
    /// A link to a web page opens the watch app that it belongs to, or on Wear OS the watch's browser. An Apple Watch without
    /// such an app tells the user that the iPhone can show the page.
    /// </remarks>
    /// <param name="uri">The link.</param>
    /// <returns>False when nothing on the watch takes the link.</returns>
    Task<bool> OpenAsync(Uri uri);

    /// <summary>Opens a link on the phone: a web page, or the phone app's page in its store.</summary>
    /// <remarks>
    /// Wear OS also takes other links that the phone knows. An Apple Watch takes only http and https, and throws
    /// FeatureNotSupportedException for others.
    /// </remarks>
    /// <param name="uri">The link.</param>
    /// <returns>What became of it.</returns>
    Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri);
}

/// <summary>What became of a link for the phone.</summary>
public enum OpenOnPhoneResult
{
    /// <summary>Wear OS: the phone got the link and opens it.</summary>
    Opened,

    /// <summary>An Apple Watch: the user can open it on the iPhone, as the watch can't open anything there.</summary>
    /// <remarks>
    /// It offers the link there with Handoff: the user opens the iPhone's app switcher and taps Safari at its bottom. The offer
    /// stands while the app is on the watch's screen, for ten minutes at most.
    /// </remarks>
    Offered,

    /// <summary>Wear OS: no phone is near, or it has nothing to open the link with.</summary>
    Failed,
}
