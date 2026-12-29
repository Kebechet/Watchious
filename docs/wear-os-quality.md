# The Wear OS quality checklist

Google reviews every app for watches against its
[Wear OS app quality](https://developer.android.com/docs/quality-guidelines/wear-app-quality) list, and an app that fails it can be
rejected. This page goes through the list (as of December 2026) for an app made with Watchious:

- **Watchious:** it is so in every Watchious app. Nothing to do.
- **The app:** Watchious can't do it for you. The right column says what to do.
- **Open:** Watchious should do it, or make it possible, and doesn't yet. The issue says what is missing.

The rules for watch faces (WO-V12, WO-P3, WO-P7, WO-P8, WO-P10, WO-G4, WO-G6 and WO-G9 to WO-G12) aren't here. For an app with [a face of its
own](system-integration.md#a-watch-face-for-wear-os) they are the app's to keep: the build only runs Google's validator on it. WO-V7, WO-V11, WO-P4 and WO-P9 are no longer in use.

## What the user sees

| Rule | | What Watchious does, and what is left |
| --- | --- | --- |
| WO-V1: text follows the font size in the watch's settings | Watchious | Text grows with the setting, and with it the `Picker` and the rings of `ProgressView` and `Gauge`. What then doesn't fit gets smaller, and a page that gets too high scrolls ([Screen sizes](../README.md#screen-sizes)). "All watches" in the [preview](../README.md#preview-inspector-and-live-mode) shows a page with the largest size on small and large watches |
| WO-V2: touch targets of at least 48x48 dp | Watchious | Every control takes touches on that much, also one that is drawn smaller, such as a `Compact` button. If you give a control a smaller `WidthRequest` or `HeightRequest`, leave space around it: where another control is, that one gets the touch |
| WO-V3: swipe to go back or close | Watchious | On every page, except where the app turns it off with [`IsBackEnabled`](../README.md#keeping-the-user-on-a-page). Do that only where leaving by accident costs something, such as during a workout. Over a [map](../README.md#maps), which moves with the finger, the swipe starts at the left edge |
| WO-V4: a long activity shows as ongoing | Watchious | Workouts, [runtime sessions](../README.md#watch-apis) and the [location with the wrist down](../README.md#location) do. Anything else that goes on in the background is the app's |
| WO-V5: the app comes back as the user left it | The app | Watchious opens the same pages again. What a page has to remember goes into its [`IPageState`](../README.md#the-apps-lifetime) |
| WO-V6: icon and name in the launcher | The app | `WatchiousAppIcon` in the project, and `android:label` in `Platforms/WearOS/AndroidManifest.xml` |
| WO-V8: a scroll bar while scrolling | Watchious | In `ScrollView` and lists |
| WO-V9, WO-V10: Tiles | Watchious | A [card](system-integration.md#cards) keeps to Material's layout for Tiles, and the build draws its picture for the watch's list. Give it a `PreviewText`, and a `PreviewValue` if it has a ring, so that the picture looks like the Tile. For [a Tile you write yourself](system-integration.md#a-tile-of-your-own-on-wear-os), both rules are yours |
| WO-V13: a black background | Watchious | On every page, and [on the always-on screen](../README.md#the-always-on-screen) also where the app has a background of its own. An app that paints its own background has to keep to black |
| WO-V14: text of at least 12 sp, or 10 sp when it isn't essential | Watchious | `Caption` is 12 sp, and text that gets smaller to fit stays at 12 dp or more. `Footnote` is 10 sp: use it only for what isn't essential |
| WO-V15: the app's icon, 48x48 dp on black, while the app starts | Watchious | Drawn from the `WatchiousAppIcon`. ⚠️ An app made before this existed sets `android:theme="@style/Theme.Watchious"` in its manifest ([App icon](../src/Watchious.Sdk/README.md#app-icon)) |
| WO-V16: nothing overlaps or is cut off, on every screen from 192 dp | Watchious | Controls near the top and bottom of a round screen get the width there is, text that doesn't fit gets smaller, and a page that is too high scrolls. What you place yourself is yours: a `ZStack`, a `NativeView`, and controls with a `WidthRequest` or `HeightRequest`. For a page that should fit without scrolling, [show less on a small screen](../README.md#screen-sizes) |

## How the app works

| Rule | | What Watchious does, and what is left |
| --- | --- | --- |
| WO-P1: [the target API level](https://support.google.com/googleplay/android-developer/answer/11926878) | Watchious | The .NET SDK sets it: 36 with .NET 10, 37 with .NET 11. Play asks for 35 |
| WO-P2: the app installs, starts and works without a crash | The app | An exception in a page shows [an error page](../README.md#errors) instead of ending the app. Test the Release build: it is a smaller app than the Debug one |
| WO-P5: the companion app connects | The app | Only for an app that needs its phone app. The template says that the app works alone (`com.google.android.wearable.standalone`); set it to `false` when it doesn't |
| WO-P6: no user name or password typed on the watch | The app | `IOAuthSignIn` opens the sign-in page on the phone, shows a code that the user confirms on another device, or takes tokens from the phone app ([Signing in](../README.md#signing-in)). `TextField.IsPassword` is for a PIN or the like, not for an account |
| 64-bit code, since 15 September 2026 | Watchious | A Release build has 32-bit and 64-bit code |

## The Play listing

| Rule | | What to do |
| --- | --- | --- |
| WO-G1: Play's policies | The app | The [declarations](shipping.md#what-the-packages-declare-and-what-play-asks-about-it) that Watchious's packages bring with them are the part you may not expect |
| WO-G2: the description | The app | Say "Wear OS", never "Android Wear", in every language the app speaks |
| WO-G3: the listing's icon | The app | Draw it from the same picture as the `WatchiousAppIcon` |
| WO-G5: screenshots | The app | At least one, square and with nothing around the app ([how](shipping.md#in-the-play-console)) |
| WO-G7: the phone app's package name and signing key | The app | The same `ApplicationId` and keystore in both, with [other version codes](shipping.md#version-numbers) |
| WO-G8: a login for the reviewers | The app | In the Play Console, for an app with paid features |
