# Catalogs & Source Generator

`Beskar.Localization.Generator` compiles JSON and GNU Gettext PO message catalogs into strongly-typed C# at build time. Consumers never parse message templates or look up string dictionaries on hot paths.

## Declaring a Catalog

Include catalog files as `<AdditionalFiles>` in your `.csproj`:

```xml
<ItemGroup>
   <AdditionalFiles Include="Locales\**\*.json" />
   <AdditionalFiles Include="Locales\**\*.po" />
</ItemGroup>
```

Annotate a `partial` non-generic class (whose enclosing types, if nested, are also `partial`) with `[LocalizationCatalog]`:

```csharp
using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Contracts.Enums;

[LocalizationCatalog(
   BaseName = "AppMessages",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   Format = CatalogSourceFormat.Auto,
   EmitNestedGroups = true,
   EmitUtf8Methods = true,
   EmitDynamicLookup = true,
   EmitPseudoLocale = true)]
[LocalizationFallback("de-CH", "de")]
[LocalizationAlias("ar-SA", "ar")]
public partial class AppMessages;
```

### File Naming & Multi-Project Layouts

Matched `<AdditionalFiles>` support standard naming and multi-project directory layouts:
- Prefixed filenames: `<BaseName>.<locale>.json` or `<BaseName>.<locale>.po` (for example, `AppMessages.en.json`, `AppMessages.de-AT.json`, `CliMessages.pl.po`).
- Catalog-named folders: `<BaseName>/<locale>.json` or `<BaseName>/<locale>.po`.
- Locale-first folders: `<locale>/<BaseName>.json` or `<locale>/<BaseName>.po`.
- GNU Gettext `LC_MESSAGES` layout: `<locale>/LC_MESSAGES/<BaseName>.po`.
- Path-qualified `BaseName` for disambiguating identically named catalogs across modules or linked files: `BaseName = "Billing/Messages"` matching `Modules/Billing/Messages.en.json` without colliding with `Modules/Shipping/Messages.en.json`.

Locale tags are canonicalized according to RFC 5646 / BCP-47 (`language-Script-REGION`).

## JSON Catalog Format

JSON files support arbitrarily nested objects flattened with `.` separators, as well as structured entry objects carrying optional XML documentation metadata:

```json
{
  "auth": {
    "errors": {
      "invalid_token": {
        "value": "Your session or access token is invalid or expired.",
        "description": "Returned when bearer or cookie authentication fails."
      },
      "forbidden": "You do not have permission to perform this action."
    }
  }
}
```

## GNU Gettext PO Format

PO files support `msgctxt` (prefixed onto `msgid` with `.`), multi-line quoted strings, `#, fuzzy` comments (emitting `BLOC013`), and `msgid_plural` with `msgstr[0..N]` mapped onto the locale's CLDR plural categories:

```po
msgid ""
msgstr ""
"Language: pl\n"
"Plural-Forms: nplurals=4; plural=(n==1 ? 0 : (n%10>=2 && n%10<=4 && (n%100<12 || n%100>14)) ? 1 : 2);\n"

msgctxt "cli"
msgid "greeting"
msgstr "Cześć, {name}!"

msgctxt "cli"
msgid "files"
msgid_plural "files_plural"
msgstr[0] "Przesłano # plik."
msgstr[1] "Przesłano # pliki."
msgstr[2] "Przesłano # plików."
msgstr[3] "Przesłano # pliku."
```

## Placeholder & ICU Syntax

### Typed Placeholders

| Syntax | Generated C# Parameter Type | Notes |
| :--- | :--- | :--- |
| `{name}` | `string` (or `ReadOnlySpan<char>` on `Write*`) | Default string placeholder |
| `{id:int}` | `int` | Optional `.NET` format specifier: `{id:int:N0}` |
| `{id:long}` | `long` | 64-bit integer |
| `{ratio:double}` | `double` | Floating-point (`{ratio:double:P1}`) |
| `{amount:decimal:C}` | `decimal` | Culture-aware currency / number formatting |
| `{at:DateTime:d}` | `DateTime` | Short/long date or custom format |
| `{at:DateTimeOffset:yyyy-MM-dd}` | `DateTimeOffset` | Timestamp with offset |
| `{day:DateOnly:d}` | `DateOnly` | Calendar date |
| `{clock:TimeOnly:t}` | `TimeOnly` | Time of day |
| `{id:Guid:N}` | `Guid` | GUID formatting |
| `{flag:bool}` | `bool` | `"true"` / `"false"` |

Standard ICU typed forms are also supported and mapped to `.NET` format specifiers:
- `{amount, number, currency}` -> `C`
- `{ratio, number, percent}` -> `P0`
- `{count, number, integer}` -> `N0`
- `{placedAt, date, short}` / `{placedAt, date, long}` -> `d` / `D`
- `{placedAt, time, short}` / `{placedAt, time, medium}` -> `t` / `T`

### ICU `plural`, `select`, and `selectordinal`

- **Cardinal plurals**: `{count, plural, =0{Empty} one{# item} other{# items}}`
- **Offset plurals**: `{count, plural, offset:1 =0{Nobody} =1{{author}} one{{author} and # other} other{{author} and # others}}` (exact matches test `count`; category selection and `#` use `count - offset`)
- **Ordinal plurals**: `{rank, selectordinal, one{#st} two{#nd} few{#rd} other{#th}}`
- **Select & nesting**: `{gender, select, female{{count, plural, one{...} other{...}}} male{...} other{...}}`
- **Apostrophe escaping**: `''` emits a literal `'`, and `'{literal}'` escapes braces per ICU MessageFormat rules.

## Generated API Surface

For a catalog `AppMessages`, the generator emits:
- `AppMessages.Locale` enum (one member per locale, plus `QpsPloc` when `EmitPseudoLocale = true`).
- `AppMessages.Keys` constants for every flattened key (`AuthErrorsInvalidToken`, `CartItems`, etc.).
- `AppMessages.Instance` implementing `ILocalizationCatalog` (for DI registration and dynamic lookup).
- `AppMessages.For(AppMessages.Locale)` / `AppMessages.For(ReadOnlySpan<char>)` / `AppMessages.FromAcceptLanguage(ReadOnlySpan<char>)` returning a zero-allocation `readonly struct Bound` carrying `Locale`, `Tag`, `Direction`, `Culture`, and nested key group structs (`bound.Cart.Items(count)`, `bound.Cart.WriteTotal(charWriter, ...)`, `bound.Cart.WriteTotalUtf8(utf8Writer, ...)`).
- Static methods directly on `AppMessages` (`Format*`, `Write*`, `Write*Utf8`).
- `GetCoverageReport()` returning `CatalogCoverageReport` with per-locale coverage counts.

## Incremental Caching

`Beskar.Localization.Generator` uses `ForAttributeWithMetadataName` and stores only immutable, value-equatable specs (`readonly record struct` and `SequenceArray<T>`) across four tracked steps (`StepDeclarations`, `StepParsedFiles`, `StepMatchedCatalogInputs`, `StepCompiledCatalogs`). Per-catalog file filtering in `StepMatchedCatalogInputs` isolates unrelated catalogs and non-catalog `<AdditionalFiles>` (such as `appsettings.json`), while location-free render specs prevent re-emitting source files when only whitespace or declaration line numbers shift.
