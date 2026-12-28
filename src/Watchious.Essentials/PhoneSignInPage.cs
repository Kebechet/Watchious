namespace Watchious.Essentials;

// What Wear OS wants of a sign-in page that the phone shows. The preview wants the same for a Wear OS watch.
internal static class PhoneSignInPage
{
    public static void ThrowIfWrong(Uri page, Uri callbackUrl)
    {
        var values = QueryText.Read(page);
        ThrowIfOther("response_type", "code");
        ThrowIfOther("code_challenge_method", "S256");
        ThrowIfOther("redirect_uri", callbackUrl.OriginalString);
        ThrowIfOther("client_id", null);
        ThrowIfOther("code_challenge", null);

        void ThrowIfOther(string name, string? expected)
        {
            var value = values.GetValueOrDefault(name);
            if (value is null || (expected is not null && value != expected))
            {
                var wanted = expected is null ? $"a {name}" : $"{name}={expected}";
                throw new ArgumentException(
                    $"Wear OS shows only a page for OAuth's authorization code with PKCE. It needs {wanted} in its address, which IOAuthSignIn.SignInWithBrowserAsync does by itself.");
            }
        }
    }

    public static void ThrowIfOtherCallback(Uri callbackUrl, Uri expected)
    {
        if (callbackUrl.OriginalString != expected.OriginalString)
        {
            throw new ArgumentException($"The user comes back only from {expected.OriginalString} here, not from {callbackUrl.OriginalString}. Take the address from GetCallbackUrl.");
        }
    }
}
