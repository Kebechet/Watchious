namespace Watchious.Essentials;

// Opens links in another app of the watch, or on the phone, where most of them belong.
public interface ILauncher
{
    // Whether an app on the watch opens such a link. An Apple Watch: only tel: and sms:. Wear OS: for a scheme of your own or of
    // another app, name it in the <queries> of Platforms/WearOS/AndroidManifest.xml, else Android always says no.
    Task<bool> CanOpenAsync(Uri uri);

    // False when nothing on the watch takes the link. A link to a web page opens the watch app that it belongs to, or on Wear OS
    // the watch's browser. An Apple Watch without such an app tells the user that the iPhone can show the page.
    Task<bool> OpenAsync(Uri uri);

    // A web page, or the phone app's page in its store. Wear OS also takes other links that the phone knows. An Apple Watch takes
    // only http and https, and throws FeatureNotSupportedException for others.
    Task<OpenOnPhoneResult> OpenOnPhoneAsync(Uri uri);
}

public enum OpenOnPhoneResult
{
    // Wear OS: the phone got the link and opens it.
    Opened,

    // An Apple Watch can't open anything on the iPhone. It offers the link there with Handoff: the user opens the iPhone's app
    // switcher and taps Safari at its bottom. The offer stands while the app is on the watch's screen, for ten minutes at most.
    Offered,

    // Wear OS: no phone is near, or it has nothing to open the link with.
    Failed,
}
