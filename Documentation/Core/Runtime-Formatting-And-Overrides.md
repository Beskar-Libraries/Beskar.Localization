# Runtime Formatting, Overrides & Observability

While compile-time catalog methods give maximum throughput on hot paths, `Beskar.Localization` also provides a reflection-free runtime pipeline for dynamic keys, live tenant wording overrides, runtime-loaded catalogs, and ambient async context.

## Dependency Injection Setup

```csharp
services
   .AddBeskarLocalization(options =>
   {
      options.FallbackStrategy = LocaleFallbackStrategy.Bcp47SubtagAndDefault;
      options.MissingKeyBehavior = MissingKeyBehavior.ReturnKey;
      options.EscapeMode = TextEscapeMode.None;
      options.EnablePseudoLocalization = true;
      options.MaxOutputLength = 16_384;
   })
   .AddCatalog(AppMessages.Instance)
   .AddCatalog(CliMessages.Instance)
   .UseInMemoryOverrides(overrides =>
   {
      overrides.TrySetOverride("en", AppMessages.Keys.PagesHeroWelcome, "Enterprise welcome, {userName}!", scopeId: "tenant-acme");
   });
```

Registered services include:
- `ILocalizationCatalogRegistry` (`CompositeLocalizationCatalogRegistry`)
- `ILocalizationFormatter` and `ILocalizedMessageSource` (`DefaultLocalizationFormatter`)
- `ILocalizationContextAccessor` (`AmbientLocalizationContextAccessor`)
- `ILocalizationOverrideProvider` (optional; enabled via `UseInMemoryOverrides` or a custom database/cache provider)
- `LocalizationMetrics` (`Meter("Beskar.Localization")`)

## Multi-Tenant Hot Overrides

`InMemoryLocalizationOverrideProvider` supports thread-safe, bounded runtime template overrides scoped by `(scopeId, locale, key)` with global fallback (`scopeId: null`). When `scopeId` is supplied to `ILocalizationFormatter.Format` / `TryWrite` / `TryWriteUtf8`, tenant overrides are checked first, followed by global overrides, and finally compiled or runtime catalogs.

Overrides honor `LocalizationFormattingOptions.MaxOutputLength` (minimum `64`, default `65_536`) to prevent untrusted CMS templates from causing unbounded buffer growth.

## Runtime Catalog Loading

For plugin or CMS-supplied catalogs not known at compile time, parse JSON or PO streams directly into an immutable, `FrozenDictionary`-backed `RuntimeLocalizationCatalog`:

```csharp
var entries = JsonCatalogParser.Parse(jsonContent);
var catalog = new RuntimeLocalizationCatalog(
   "PluginMessages",
   LocaleTag.English,
   new Dictionary<LocaleTag, IReadOnlyDictionary<string, CatalogEntryRecord>>
   {
      [LocaleTag.English] = entries
   });
```

`PoCatalogParser.Parse(...)` provides the same capability for GNU Gettext `.po` files.

## Output Escaping

Pass `TextEscapeMode` to `ILocalizationFormatter` or `LocalizationBufferWriter` to escape placeholder values directly while streaming into `IBufferWriter<char>` or `IBufferWriter<byte>`:
- `TextEscapeMode.None` - raw text.
- `TextEscapeMode.Html` - escapes `&`, `<`, `>`, `"`, `'`.
- `TextEscapeMode.HtmlAttribute` - additionally escapes `\r` and `\n`.
- `TextEscapeMode.JsonString` - escapes JSON control characters, quotes, and backslashes.
- `TextEscapeMode.UrlComponent` - RFC 3986 percent-encoding over UTF-8 bytes.

## Ambient Context (`AsyncLocal`)

Use `ILocalizationContextAccessor.Push(context)` with a `using` block to flow `Locale`, `Culture`, `Direction`, and `ScopeId` across asynchronous calls without threading parameters through every service method.

## OpenTelemetry Metrics

`LocalizationMetrics` exposes counters under `Meter("Beskar.Localization")`:
- `beskar.localization.lookups` (hits)
- `beskar.localization.missing_keys` (misses)
- `beskar.localization.overrides` (override hits)
- `beskar.localization.negotiations` (HTTP / `Accept-Language` negotiations)

## NativeAOT & Trimming

Every package is marked `<IsAotCompatible>true</IsAotCompatible>`, uses zero reflection or `MakeGenericType`, avoids argument boxing via the discriminated `LocalizationArgument` struct, and is verified under `PublishTrimmed=true` + `TrimMode=full`.
