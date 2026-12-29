# Kebechet.Watchious.FoundationModels

Asks Apple's own language model from a [Watchious](https://github.com/Kebechet/Watchious) app on an Apple Watch. Watchious is a .NET MAUI
alternative for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders
it as native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

`IPrivateCloudCompute`: Apple's model on Private Cloud Compute as an `IChatClient` of Microsoft.Extensions.AI. It needs neither an API key nor a
server of the app's. It uses Apple's Foundation Models framework on watchOS. Wear OS has no such model.

## When an app needs it

For an app that asks a model and doesn't want to pay for one or run a server. 🛑 Apple gives the entitlement for it only to members of the App
Store Small Business Program whose apps have fewer than two million first-time downloads
([Apple](https://developer.apple.com/private-cloud-compute/)). A model of another provider needs no package of Watchious's
([AI in a watch app](https://github.com/Kebechet/Watchious/blob/main/docs/ai.md)). The SDK doesn't add this package: the app references it at the
SDK's version, `$(WatchiousVersion)`, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.FoundationModels" Version="$(WatchiousVersion)" />
  <WatchiousEntitlement Include="PrivateCloudCompute" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.FoundationModels` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

```csharp
using Watchious.FoundationModels;

builder.Services.AddPrivateCloudCompute();
```

Then a page or service injects `IPrivateCloudCompute`:

```csharp
if (Cloud.IsAvailable)
{
    using var chat = Cloud.CreateChatClient();
    await foreach (var update in chat.GetStreamingResponseAsync("How long should I rest after a 10 km run?"))
    {
        answer += update.Text;
        StateHasChanged();
    }
}
```

The model can call functions of the app, such as one that reads the watch's battery: with `ChatOptions.Tools`, and `UseFunctionInvocation` of the
package `Microsoft.Extensions.AI`. With `GetResponseAsync<T>` of the same package, the answer is an object instead of a text. A question can have
pictures too, as `DataContent`.

## More

"Apple's own model" in [AI in a watch app](https://github.com/Kebechet/Watchious/blob/main/docs/ai.md#apples-own-model).
