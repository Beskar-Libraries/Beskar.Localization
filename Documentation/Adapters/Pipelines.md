# Pipelines Adapter (`Beskar.Localization.Pipelines`)

`Beskar.Localization.Pipelines` replaces `Beskar.Pipelines`'s dictionary localizer with compile-time `Beskar.Localization` catalogs and runtime overrides while optionally preserving built-in stage messages.

## Registration

```csharp
services
   .AddBeskarLocalization()
   .AddCatalog(AppMessages.Instance);

services
   .AddBeskarPipelines()
   .UseBeskarLocalization(
      syncLanguageOptions: true,
      fallbackToBuiltInMessages: true,
      includePseudoLocales: false);
```

`UseBeskarLocalization`:
- Replaces `IPipelineLocalizer` with `CatalogPipelineLocalizer`.
- Queries `ILocalizationFormatter.TryWrite(...)` first via a pooled `ArrayBufferWriter<char>` so runtime `ILocalizationOverrideProvider` entries and compiled catalogs both take precedence over built-in stage strings.
- Falls back cleanly to `DictionaryPipelineLocalizer` for standard stage keys (such as `ratelimit.exceeded` or `auth.unauthorized`) when `fallbackToBuiltInMessages` is `true`, and honors `fallbackToBuiltInMessages: false` strictly.
- Synchronizes `LanguageOptions.SupportedLanguages` and `DefaultLanguage` from `ILocalizationCatalogRegistry` (filtering pseudo-locales unless `includePseudoLocales: true`), with an optional `configureLanguageOptions` callback.

## Localized `PipelineError` Factories

`LocalizedPipelineErrors` provides zero-boxing factories for all 8 `PipelineError` kinds:
- `Validation`
- `Unauthorized`
- `Forbidden`
- `NotFound`
- `Conflict`
- `RateLimited`
- `Unavailable`
- `Unexpected`

```csharp
var error = LocalizedPipelineErrors.Forbidden(
   formatter,
   context.Language.AsSpan(),
   "auth.forbidden",
   AppMessages.Keys.AuthErrorsForbidden);
```

## `PipelineContext` Extensions

Bridge `PipelineContext` directly into `Beskar.Localization` types:

```csharp
var localeTag = pipelineContext.GetLocaleTag();
var locContext = pipelineContext.ToLocalizationContext(scopeId: tenantId);
```
