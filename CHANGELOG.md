# Changelog

## [1.0.0]
- Initial release: `PickDate`, `PickTime`, `PickDateTime` (+ async variants).
- Android Material 3, iOS `UIDatePicker`, macOS `NSDatePicker`, Windows native Win32 dialog (`NDTP.dll`), uGUI picker for WebGL / Linux / fallback.
- `disablePast` and `min` (time) options on all pick calls, enforced on every platform.
- GitHub Actions that build and commit the Windows DLL and macOS bundle.
- Results as Local, UTC or as-picked.
