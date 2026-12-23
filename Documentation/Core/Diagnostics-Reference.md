# Diagnostics Reference (`BLOC001`-`BLOC018`)

All diagnostics are emitted at compile time by `Beskar.Localization.Generator` under category `Beskar.Localization`.

| ID | Default Severity | Summary | Common Fix |
| :--- | :---: | :--- | :--- |
| **`BLOC001`** | Error | Catalog type (or an enclosing type) is not `partial`, or is generic. | Mark the `[LocalizationCatalog]` type and every enclosing type `partial` and remove generic type parameters. |
| **`BLOC002`** | Error | Invalid BCP-47 locale tag. | Use a valid RFC 5646 tag such as `en`, `de-AT`, or `zh-Hant-TW` without trailing/consecutive singletons. |
| **`BLOC003`** | Error | No `.json` or `.po` `<AdditionalFiles>` matched the catalog `BaseName`. | Add `<AdditionalFiles Include="Locales\**\*.json" />` (or `*.po`) and match `BaseName` to file prefixes. |
| **`BLOC004`** | Error | Default locale file is missing among matched `<AdditionalFiles>`. | Add `<BaseName>.<DefaultLocale>.json` (or `.po`), or update `DefaultLocale`. |
| **`BLOC005`** | Error | Malformed JSON or PO file syntax. | Fix the JSON/PO syntax error reported in the diagnostic message. |
| **`BLOC006`** | Error | Duplicate localization key in a catalog file. | Remove or rename duplicate keys (including flattened JSON paths or duplicate PO `msgctxt`+`msgid`). |
| **`BLOC007`** | Error | Missing translation key compared to default locale. | Add the missing key to the target locale file (or disable strict completeness if intentional). |
| **`BLOC008`** | Warning | Extra orphaned translation key not present in default locale. | Remove the stale key or add it to the default locale catalog. |
| **`BLOC009`** | Error | Placeholder set differs from default locale. | Ensure every translation uses the exact same placeholder names as the default locale. |
| **`BLOC010`** | Error | Placeholder type conflicts with default locale. | Align typed placeholders (for example, `{count:int}`) across all locales. |
| **`BLOC011`** | Error | Malformed message template or ICU syntax. | Fix unbalanced braces, invalid `plural`/`select`/`selectordinal` branches, or malformed format specs. |
| **`BLOC012`** | Warning | Plural expression is missing a required CLDR plural category for that locale. | Add the missing CLDR branch (for example, `few` and `many` for Polish; `zero`, `two`, `few`, `many` for Arabic). |
| **`BLOC013`** | Warning | PO entry is marked `#, fuzzy` or has an empty translation value. | Review the translation, populate `msgstr`, and remove the `fuzzy` flag. |
| **`BLOC014`** | Error | Generated C# identifier collides with another key, group, or reserved member (`Locale`, `Tag`, `Direction`, `Culture`). | Rename the conflicting key or disable `EmitNestedGroups` if a key shares a name with a child group. |
| **`BLOC015`** | Error | Multiple `<AdditionalFiles>` resolved to the same locale for one catalog. | Keep one file per `(BaseName, locale)` pair. |
| **`BLOC016`** | Error | Invalid or cyclic `[LocalizationFallback]` / `[LocalizationAlias]` mapping. | Break cycles and ensure both source and target tags are valid BCP-47 tags. |
| **`BLOC017`** | Error | A locale listed in `RequiredLocales` has no matching file. | Add the missing locale file or remove the locale from `RequiredLocales`. |
| **`BLOC018`** | Warning | `select` expression is missing a branch defined in the default locale. | Add the missing `select` case (or verify `other` fallback) in the target locale. |
