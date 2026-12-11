# Unity Native Date Picker & Time Picker

[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

Native date picker and time picker for Unity (Android, iOS, macOS, Windows, WebGL, Editor). Independent `PickDate` / `PickTime` / `PickDateTime` calls. Results as Local, UTC or as-picked.

| Platform | UI |
|---|---|
| Android | Material 3 `MaterialDatePicker` / `MaterialTimePicker` |
| iOS | `UIDatePicker` bottom sheet |
| macOS (Standalone + Editor) | `NSDatePicker` sheet via `NDTP.bundle` |
| Windows (Standalone + Editor) | Native Win32 `MonthCal` / `DateTimePicker` dialog via `NDTP.dll` (x64), non-blocking |
| Linux | Built-in uGUI picker |
| WebGL | Built-in uGUI picker, or the browser's own input (`UseBrowserPickerOnWebGL = true`) |

If a native layer is missing (for example `NDTP.dll` has not been built yet), the uGUI picker is used automatically.

## Install

Package Manager → **+** → **Add package from git URL**:

```
https://github.com/Abhiwan-Tech-Solutions/unity-native-date-time-picker.git
```

Pin a version with `#1.0.0` at the end. Requires Unity 6 (6000.0+).

Import the **Demo** sample from the package's Samples tab to try it.

## Usage

```csharp
using NativePickers;

NativeDateTimePicker.PickDate(r => { if (r.Confirmed) Debug.Log(r.Value); },
    initial: DateTime.Today, min: DateTime.Today, output: TimeBase.Utc);

NativeDateTimePicker.PickTime(r => { if (r.Confirmed) Debug.Log(r.Value); },
    use24Hour: null /* device setting */, output: TimeBase.Local);

PickResult r = await NativeDateTimePicker.PickDateTimeAsync(output: TimeBase.Utc);
```

### No past dates or times

```csharp
// Past days are disabled.
NativeDateTimePicker.PickDate(onResult, disablePast: true);

// Times before now are disabled (when the picked day is today).
NativeDateTimePicker.PickTime(onResult, disablePast: true);

// Past days disabled; once today is chosen, past times are disabled too.
NativeDateTimePicker.PickDateTime(onResult, disablePast: true);

// Any custom minimum, e.g. at least tomorrow 09:00:
NativeDateTimePicker.PickDateTime(onResult, min: DateTime.Today.AddDays(1).AddHours(9));
```

"Now" is device-local time, rounded up to the next whole minute. `min` and `disablePast` can be combined; the later one wins.

| Platform | Past dates | Past times |
|---|---|---|
| Android | Disabled in the calendar | Material has no minimum, so an earlier time shows "Pick HH:mm or later" and reopens at the minimum |
| iOS | `minimumDate` | `minimumDate` on the time wheels |
| macOS | `minDate` | `minDate` on the time picker |
| Windows | `MonthCal` range | `DateTimePicker` range; an earlier time is rejected with a beep and reset to the minimum |
| WebGL / uGUI | Greyed out | Earlier hours and minutes greyed out and snapped to the minimum |

As a safety net the returned value is always clamped to the minimum, whatever the platform does.

`PickResult`: `Confirmed`, `Cancelled`, `Error`, `Value` (per `TimeBase`), `Picked` (raw wall clock), `Offset`.

| TimeBase | Meaning |
|---|---|
| `Local` | `DateTimeKind.Local`, device time zone |
| `Utc` | picked wall clock converted to UTC |
| `AsPicked` | `Unspecified`, exactly what the user saw |

Notes
- .NET "local" and "system" time zone are the same, so `AsPicked` is offered instead of a separate System option.
- One picker at a time; a second call returns `Error`.
- Editor: Windows uses `NDTP.dll` and macOS uses `NDTP.bundle` (both native, also usable from editor scripts). The uGUI picker needs Play Mode. After rebuilding a binary, restart the Editor because Unity keeps native plugins locked. `NativeDateTimePicker.ForceFallbackUi = true` forces the uGUI picker everywhere.
- Android hosts the Material pickers in a transparent activity and pulls `material` and `appcompat` through Gradle. Colours are set in `Plugins/Android/NativeDateTimePicker.androidlib/res/values/styles.xml`.
- WebGL: `TimeZoneInfo.Local` is UTC under IL2CPP, so the offset is read from the browser.

## Native binaries (Windows DLL, macOS bundle)

Unity cannot compile native desktop code, so the binaries are prebuilt and committed:

| Binary | Built by | Locally |
|---|---|---|
| `Plugins/Windows/x86_64/NDTP.dll` | **Build native plugins** workflow, `windows` job (`windows-latest`, MSVC, static CRT) | `Native~/Windows/build_windows.ps1` |
| `Plugins/macOS/NDTP.bundle` | **Build native plugins** workflow, `macos` job (`macos-latest`) | `Native~/macOS/build_macos.sh` |

One workflow (`.github/workflows/build-native.yml`) builds both in parallel and commits both binaries plus their `.meta` files in a single commit. It runs on changes under `Native~/` or manually from the Actions tab. The macOS bundle is ad-hoc signed; sign and notarize it in your own pipeline if you distribute outside the App Store. The Windows DLL is unsigned and x64 only (no ARM64 build yet).

The Windows dialog runs on its own thread, so the game keeps rendering while it is open. Results are picked up on the main thread (in the Editor via `EditorApplication.update`, so it also works outside Play Mode).

## Contributing

Issues and PRs welcome. Sources: `Runtime/` (C#), `Plugins/` (Android, iOS, WebGL), `Native~/macOS/` (macOS source).

## License

MIT, see [LICENSE](LICENSE).
