# Would C# translated to Monkey C fit on a Garmin watch?

Three Connect IQ apps with the same pages, to answer the question of https://github.com/Kebechet/Watchious/issues/501.
Nothing here is part of Watchious or of its packages.

| Folder | App |
|---|---|
| `empty` | **A.** One view with a text: what any app takes |
| `handwritten` | **B.** The pages as a Garmin developer would write them |
| `translated` | **C.** The pages as a translator would generate them from the Razor files next to them, on a small runtime |
| `shared` | The measuring, which is the same code in all three |

⚠️ Garmin's compiler hasn't seen this code yet, and no number has been measured.

## What a translator would do (app C)

`translated/source/pages` has a `.mc` file for each `.razor` and `.cs` file. It was written by hand, after these rules only:

- The tree is built as the Razor compiler's C# builds it, with the same sequence numbers and keys.
- Each lambda is a class with the variables it uses. A method group is a `Method`.
- A property is a pair of functions, or one if it is read-only.
- An async method is a class with a `moveNext()`, which goes from one `await` to the next.
- `List<T>`, `$"..."` and `ToString("00")` go through helpers.

`translated/source/runtime` stands in for .NET, Blazor and Watchious. What makes the result better than a real one's:

- It has only what these pages use. A real one also needs parameters of components, cascading values, exceptions of async methods, styles and all the other controls.
- `List`, `Label` and `Button` are part of the runtime. In Watchious they are components of their own.
- The content of a control is built in its place, not with a lambda.

## Build

Needs the [Connect IQ SDK with `monkeyc` on the PATH](https://developer.garmin.com/connect-iq/reference-guides/monkey-c-command-line-setup/) and a developer key.

```bash
./build.sh ~/developer_key.der
```

This makes `bin/<app>-<watch>.prg` for each app and watch, and prints their sizes. `bin/<app>-<watch>.txt` tells what the code and the data take.

| Watch | Why | Memory of an app |
|---|---|---|
| [Instinct 2](https://developer.garmin.com/connect-iq/device-reference/instinct2/) (`instinct2`) | Buttons only, little memory | 98,304 bytes |
| [Forerunner 255](https://developer.garmin.com/connect-iq/device-reference/fr255/) (`fr255`) | Buttons only, middle class | 524,288 bytes |
| [fēnix 8 47 mm](https://developer.garmin.com/connect-iq/device-reference/fenix847mm/) (`fenix847mm`) | New, with a touchscreen and all buttons | 786,432 bytes |

## Measure

In the simulator, the log is what `monkeydo` prints:

```bash
connectiq &
monkeydo bin/translated-instinct2.prg instinct2
```

On a watch, copy the `.prg` into `GARMIN/APPS`, and make an empty file `GARMIN/APPS/LOGS/translated-instinct2.TXT`, which gets the log. ⚠️ Without that file there is none.

1. Start the app and press its menu button on the start page. It then uses all pages by itself. Wait for `over` in the log.
2. In B and C, open the workout page and press the menu button there. The app completes a set every five seconds for 30 minutes, and logs its memory every five. ⚠️ Set a heart rate in the simulator, so that it changes too.

```
translated, 20 rows: press <median> ms, slowest <slowest>; build <ms>, compare <ms>, draw <ms>
translated, 20 rows: <used> B, peak <peak>, limit <limit>
```

- **press:** from the button to the end of the redraw, for 50 presses. ⚠️ Only a real watch tells how long it takes.
- **build, compare, draw:** the average of the same presses. B only draws, and A logs only its memory.
- **details 1, 10, 100:** the memory after opening and closing the details page that often. It must not grow.
- If the log ends without `over`, the app has stopped. The 100 rows come last, as they need the most memory. On a watch, `GARMIN/APPS/LOGS/CIQ_LOG.YAML` has the error.

## Decide

The limits are a proposal. ❗ Agree on them before the first measurement.

| | Go on | Stop |
|---|---|---|
| Peak memory of C on the Instinct 2 | At most 60% (58,982 bytes) | More than 80% (78,643 bytes) |
| Peak memory of C compared with B | At most 2 times | More than 3 times |
| Press to redraw on a real watch, median | At most 100 ms | More than 250 ms |
| 100 times details page and back | Memory comes back to the start | It keeps growing |
| 30 minutes of workout | No crash | Crashes that come from the design |

What each result means is in https://github.com/Kebechet/Watchious/issues/501. The numbers go there too.
