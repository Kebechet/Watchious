# Kebechet.Watchious.Controls

The controls of [Watchious](https://github.com/Kebechet/Watchious), a .NET MAUI alternative for Wear OS and watchOS,
using the Blazor rendering engine. A watch app is written once in C# and Razor; Watchious renders it as native SwiftUI
on Apple Watch and native Compose on Wear OS, and the app's C# runs on the watch itself.

⚠️ **Status: preview.** The API can still change from one version to the next.

## What it is

The Razor controls with SwiftUI's names (`VStack`, `HStack`, `ZStack`, `Grid`, `Spacer`, `ScrollView` (down or to the side), `List`, `Virtualize` for long
ones and `SwipeView` for a row's actions, `TabView`, `Label`, `Button`, `Toggle`, `CheckBox`, `RadioButton`, `Image`, `Picker`, `PickerGroup`, `DatePicker`, `TimePicker`, `DurationPicker`, `TextField`, `Editor`...), the controls that only Wear OS has in the `Wear` namespace, page navigation, and the app builder (`WatchiousApp.CreateBuilder()`, with dependency injection, as in MAUI). A source generator in the
package turns each `@page` route into a typed method on `Routes`, so navigation is checked by the compiler. Every
control has the properties of MAUI's views: `Margin`, `WidthRequest`, `HeightRequest`, `IsVisible`, `IsEnabled`, `Opacity`,
`InputTransparent`, `BackgroundColor`, `Background`, and `Padding` on those that hold others, and `IsPlaceholder` shows grey
shapes in its place while the page loads. `ScrollIntoViewAsync` scrolls to any of them, and `IsFocused` gives a control with a
value the crown. `HorizontalOptions` and
`VerticalOptions` (`LayoutOptions.Start`, `Center`, `End`, `Fill`) follow MAUI's rules too: a `VStack` places a child by its
`HorizontalOptions` within its own width, an `HStack` by its `VerticalOptions`, and a page that doesn't scroll by both, its
content centered otherwise. A page
inherits `PageBase` (`@inherits PageBase`, MAUI's `ContentPage`) to set its own `BackgroundColor` or `Background`
(MAUI's `Color`, `Colors` and gradient brushes), and `builder.ConfigureTheme(...)` sets the app's default. `builder.ConfigureFonts(...)` adds fonts of the app's own for `FontFamily`. `PageBase` also has
MAUI's `OnAppearing` and `OnDisappearing`, for a page that reloads its data each time it is on top of the stack.

```razor
<ScrollView>
    <VStack Spacing="8">
        <Label Style="TextStyle.Title">Hello, watch!</Label>
        <Label>Count: @count</Label>
        <Button Text="+1" OnClick="() => count++" />
    </VStack>
</ScrollView>

@code {
    private int count;
}
```

## When an app needs it

Always, and `Kebechet.Watchious.Sdk` adds it to every app at the SDK's version, so an app doesn't reference it itself.
Start from the template, whose first page is the one above:

```bash
dotnet new install Kebechet.Watchious.Templates
dotnet new watchious -n MyWatchApp
```

## More

Every control, with what it is on each platform: "Controls" in the
[Watchious README](https://github.com/Kebechet/Watchious#controls).
