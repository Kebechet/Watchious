namespace Watchious.Essentials;

/// <summary>What the user needs to sign in on another device, from IOAuthSignIn.RequestCodeAsync.</summary>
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

    /// <summary>
    /// What the user types on the page. Show it also with PageWithCode: the page asks the user to compare it.
    /// </summary>
    public string UserCode { get; }

    /// <summary>The page where the user types the code. Short enough to type on another device.</summary>
    public Uri Page { get; }

    /// <summary>
    /// The page with the code filled in, for ILauncher.OpenOnPhoneAsync or a QR code. Null from servers without one.
    /// </summary>
    public Uri? PageWithCode { get; }

    /// <summary>Until when the user can confirm the code.</summary>
    public DateTimeOffset ExpiresAt { get; }

    internal string DeviceCode { get; }

    internal TimeSpan Interval { get; }
}
