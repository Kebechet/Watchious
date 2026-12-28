# Kebechet.Watchious.InAppBilling

Sells subscriptions and other digital goods in a [Watchious](https://github.com/Kebechet/Watchious) app. Watchious is a .NET MAUI alternative
for Wear OS and watchOS, using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as
native SwiftUI on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

`IInAppBilling`: reads products with their prices, opens the store's own purchase screen, and tells what the user owns. It uses StoreKit 2 on
watchOS and Google's Play Billing Library on Wear OS, and confirms each purchase to the store.

## When an app needs it

When it sells something that is used in the app. With few exceptions, the rules of the
[App Store](https://developer.apple.com/app-store/review/guidelines/#in-app-purchase) and of
[Google Play](https://support.google.com/googleplay/android-developer/answer/9858738) ask for their own purchases there. The SDK doesn't add
this package: the app references it at the SDK's version, `$(WatchiousVersion)`, and registers it:

```xml
<ItemGroup>
  <PackageReference Include="Kebechet.Watchious.InAppBilling" Version="$(WatchiousVersion)" />
</ItemGroup>
```

⚠️ **With Central Package Management** (a `Directory.Packages.props`), leave `Version` off and give `Kebechet.Watchious.InAppBilling` a
`PackageVersion` there at the SDK's version, written out (a library project has no `$(WatchiousVersion)`). Nothing reports it left at an
older version, so an update of the SDK changes it too.

```csharp
using Watchious.InAppBilling;

builder.Services.AddInAppBilling();
```

Then a page or service injects `IInAppBilling`:

```csharp
var products = await Billing.GetProductsAsync(["premium.monthly"]);
var result = await Billing.PurchaseAsync(products[0]);
isPremium = result.Status == PurchaseStatus.Purchased;
```

At the next start `GetPurchasesAsync` tells what the user owns. The products are made in App Store Connect and in the Play Console.

## More

"Purchases and subscriptions" in the [Watchious README](https://github.com/Kebechet/Watchious#purchases-and-subscriptions).
