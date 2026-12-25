namespace Watchious.Essentials;

// What IOAuthSignIn.RequestCodeAsync got from the server.
public sealed class SignInCode
{
    internal SignInCode(string deviceCode, string userCode, Uri page, Uri? pageWithCode, DateTimeOffset expiresAt, TimeSpan interval)
    {
        DeviceCode = deviceCode;
        UserCode = userCode;
        Page = page;
        PageWithCode = pageWithCode;
        ExpiresAt = expiresAt;
        Interval = interval;
    }

    // What the user types on the page. Show it also with PageWithCode: the page asks the user to compare it.
    public string UserCode { get; }

    // Short enough to type on another device.
    public Uri Page { get; }

    // Has the code filled in, for ILauncher.OpenOnPhoneAsync or a QR code. Null from servers without one.
    public Uri? PageWithCode { get; }

    public DateTimeOffset ExpiresAt { get; }

    internal string DeviceCode { get; }

    internal TimeSpan Interval { get; }
}
