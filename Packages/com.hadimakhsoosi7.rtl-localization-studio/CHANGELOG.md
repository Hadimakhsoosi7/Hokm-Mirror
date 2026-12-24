# Changelog

## [Unreleased]
- Digits of the fonts in `digitFonts` (profile) follow the `Digits` setting of the selected language in every text.
- CSV import can add phrases: a row with an empty `Id` creates its key. Importing the same file again is safe.
- Numbered placeholders are checked on import, also for entries that are not Smart Strings.
- `{0:text}` slots accept names and other text; registered text inside a slot is translated too.
- Script-written text that exists under several keys is translated when all of those keys share one translation.
- Numbers keep their written form (`05`, `1,000`) and Persian digits stay unchanged while Persian is selected.
- Code audit finds returned messages, arrays, toasts, interpolation and concatenation, not only `.text =`.
- `SourceTextIndex.Translate(text)` translates text that has no label, such as share messages and notifications.
- `translateUnboundText` in the profile translates registered text on labels without a `LocalizedLabel` at runtime. `LocalizationIgnore` and typed input are excluded.
- `Game Language (Play Mode)` menu selects the language for testing in Play Mode.

## [1.0.1] - 2026-11-12
- `.unitypackage` release for drag-and-drop installs (imports into `Assets/RTLLocalizationStudio`).
- Offers to install Unity Localization automatically when it is missing (for `.unitypackage` installs).
- Assemblies compile only when Unity Localization is present, so a missing dependency no longer causes compile errors.
- "Open README" now works for git, tarball and `Assets` installs.

## [1.0.0] - 2026-11-12
- First standalone release.
- RTLTMPro bridge moved into the package (`RTL/`); enabled automatically via the `RTL_LOCALIZATION_RTLTMPRO` define when an `RTLTMPro` assembly exists.
- Studio folder pickers default to `Assets` instead of project-specific folders.
