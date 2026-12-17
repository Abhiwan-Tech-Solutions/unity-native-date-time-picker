# Changelog

## [1.1.0]
### Added
- `disablePast` option and a time `min` on `PickDate`, `PickTime`, `PickDateTime` (and async variants), enforced on every platform.
- Native Windows picker (`NDTP.dll`, Win32 dialog, non-blocking, works in the Windows Editor).
- Single GitHub workflow (`build-native.yml`) that builds the Windows DLL and macOS bundle and commits both.

### Fixed
- Android: `build.gradle` no longer uses unreplaced `**APIVERSION**` placeholders, and the library now takes its compile SDK and build-tools from Unity's `unityLibrary` (no more "licences not accepted" for a build-tools version Unity did not install).
- Android: removed the manifest `package` attribute (the Gradle `namespace` is used).
- WebGL: "now" and "today" use the browser's local time instead of UTC.

## [1.0.0]
- Initial release: `PickDate`, `PickTime`, `PickDateTime` (+ async variants), results as Local, UTC or as-picked.
- Android Material 3, iOS `UIDatePicker`, macOS `NSDatePicker`, built-in uGUI picker for WebGL / Linux / fallback.
