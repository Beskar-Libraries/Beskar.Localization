# CLDR Plurals & Negotiation

## BCP-47 `LocaleTag`

`LocaleTag` parses and canonicalizes RFC 5646 / BCP-47 tags into `language-Script-REGION` casing (for example, `zh_hant_tw` -> `zh-Hant-TW`, `de_AT` -> `de-AT`), validates against dangling or consecutive singleton subtags, and exposes:
- `Canonical` (`de-AT`) and `Normalized` (`de-at`)
- `PrimaryLanguage` (`de`), `Script` (`Hant`), `Region` (`AT`)
- `Direction` (`TextDirection.LeftToRight` / `TextDirection.RightToLeft`), `IsRightToLeft`, and `HtmlDirection` (`"ltr"` / `"rtl"`)
- `IsPseudoLocale` (`qps-ploc`, `qps-plocm`)
- `GetParent()` for clean parent fallback (`zh-Hant-TW` -> `zh-Hant` -> `zh`), stripping trailing RFC 5646 extension singletons automatically

```csharp
var tag = LocaleTag.Parse("ar_eg", CultureInfo.InvariantCulture);
// tag.Canonical == "ar-EG"
// tag.IsRightToLeft == true
// tag.GetParent().Canonical == "ar"
```

## CLDR TR35 Plural Rules

`CldrPluralRules` implements CLDR TR35 cardinal and ordinal rules using O(1) `ReadOnlySpan<char>` switch dispatch and zero heap allocations:

```csharp
var plFew = CldrPluralRules.SelectCardinal("pl", 23);     // PluralCategory.Few
var plMany = CldrPluralRules.SelectCardinal("pl", 12);    // PluralCategory.Many
var arTwo = CldrPluralRules.SelectCardinal("ar", 2);      // PluralCategory.Two
var arMany = CldrPluralRules.SelectCardinal("ar", 11);    // PluralCategory.Many
var enOrd = CldrPluralRules.SelectOrdinal("en", 22);      // PluralCategory.Two ("22nd")
```

For fractional or fixed-precision numbers (where trailing zeros affect `v` and `f` operands per CLDR TR35, such as `1.0` vs. `1`), construct `PluralOperands` from a formatted number span or `decimal`:

```csharp
var operands = PluralOperands.FromDecimal(1.50m);
var category = CldrPluralRules.SelectCardinal("fr", operands);
```

Built-in rule families cover 40+ languages including English/Germanic (`one`/`other`), French/Italian/Spanish (`one`/`many`/`other`), Polish (`one`/`few`/`many`/`other`), Russian/Ukrainian/Belarusian, Czech/Slovak, Croatian/Serbian/Bosnian, Lithuanian, Latvian, Slovenian, Romanian, Arabic (all 6 categories: `zero`/`one`/`two`/`few`/`many`/`other`), Hebrew, Welsh, Irish, Scottish Gaelic, Maltese, Breton, Icelandic, Macedonian, Filipino, and East/Southeast Asian zero-inflection languages (`zh`, `ja`, `ko`, `vi`, `th`, `id`, `ms`).

## RFC 9110 `Accept-Language` Negotiation

`AcceptLanguageNegotiator` negotiates weighted `Accept-Language` headers over either UTF-16 (`Negotiate`) or raw UTF-8 header bytes (`NegotiateUtf8`) with zero heap allocations:

```csharp
LocaleTag[] supported =
[
   LocaleTag.Parse("en", CultureInfo.InvariantCulture),
   LocaleTag.Parse("de", CultureInfo.InvariantCulture),
   LocaleTag.Parse("pl", CultureInfo.InvariantCulture)
];

var matched = AcceptLanguageNegotiator.Negotiate(
   "fr-CH, fr;q=0.9, de-AT;q=0.8, en;q=0.7, *;q=0.5",
   supported,
   LocaleTag.English);
// matched.Canonical == "de"
```

Negotiation handles:
- Quality weights `q=0.0` through `q=1.0` (up to 3 fractional digits; `q=0` explicitly excludes a tag).
- Wildcard `*` matching the default or first non-excluded supported locale.
- Custom `[LocalizationAlias]` mappings (for example, `ar-SA` -> `ar`) and `[LocalizationFallback]` chains (for example, `de-CH` -> `de`).
- Automatic BCP-47 parent subtag stripping (`de-AT` -> `de`).

## Runtime Fallback Strategies

`LocalizationFormattingOptions.FallbackStrategy` controls how `DefaultLocalizationFormatter` resolves a requested locale against a catalog:
- `Bcp47SubtagAndDefault` (default): exact -> custom fallbacks/aliases -> BCP-47 parent chain -> catalog `DefaultLocale`.
- `ExactOrDefault`: exact locale match, otherwise directly `DefaultLocale`.
- `ParentOnly`: exact -> parent chain; fails (`false`) if no match exists without falling back to `DefaultLocale`.
- `Strict`: requires exact locale presence in the catalog; otherwise fails (`false`).
