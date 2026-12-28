# Kebechet.Watchious.Authentication

The watch's own ways to sign in for a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI alternative
for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as
native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

- `IAppleSignInAuthenticator` and `AppleSignInButton`: Sign in with Apple on an Apple Watch.
- `ICredentialManager`: a password, a passkey or a Google account that the user has saved, on Wear OS, through Android's Credential Manager.

Nobody types a password on a watch with either of them.

## When an app needs it

When its users have accounts of these kinds. An app with a sign-in server of its own doesn't need it: `IOAuthSignIn` of
`Kebechet.Watchious.Essentials`, which every app has, signs in on a web page or with a code on both watches. The SDK doesn't add this package:
the app references it at the SDK's version, `$(WatchiousVersion)`, and registers what it uses:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.Authentication" Version="$(WatchiousVersion)" />
  <!-- For Sign in with Apple -->
  <WatchiousEntitlement Include="SignInWithApple" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.Authentication` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

```csharp
using Watchious.Authentication;

builder.Services.AddAppleSignIn();
builder.Services.AddCredentialManager();
```

Then a page or service injects them. Each says with `IsSupported` whether this watch has it:

```csharp
if (AppleSignIn.IsSupported)
{
    var account = await AppleSignIn.AuthenticateAsync(new AppleSignInOptions { Nonce = nonce });
    await Server.SignInWithAppleAsync(account.IdToken);
}
else if (Credentials.IsSupported)
{
    var answer = await Credentials.GetCredentialAsync(new GetCredentialOptions { IncludePasswords = true });
    // answer.Credential is null when the user has nothing saved or closed the watch's screen: go on with IOAuthSignIn.
}
```

## More

"Accounts of Apple and Google" in the [Watchious README](https://github.com/Kebechet/Watchious#accounts-of-apple-and-google).
