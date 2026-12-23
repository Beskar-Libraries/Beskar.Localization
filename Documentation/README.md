# Beskar.Localization Documentation

## Core Guides
- [Catalogs & Source Generator](Core/Catalogs-And-Source-Generator.md) - `[LocalizationCatalog]`, JSON and GNU Gettext PO formats, typed placeholders, ICU `plural`/`select`/`selectordinal`, generated APIs, and incremental caching.
- [CLDR Plurals & Negotiation](Core/Cldr-Plurals-And-Negotiation.md) - BCP-47 `LocaleTag`, CLDR TR35 cardinal/ordinal rules across 40+ languages, RFC 9110 `Accept-Language` span negotiation, and fallback strategies.
- [Runtime Formatting & Overrides](Core/Runtime-Formatting-And-Overrides.md) - DI setup, per-tenant live overrides, runtime JSON/PO loading, XSS/JSON/URL escaping, `AsyncLocal` ambient context, OpenTelemetry metrics, and NativeAOT.
- [Diagnostics Reference (`BLOC001`-`BLOC018`)](Core/Diagnostics-Reference.md) - Complete compile-time diagnostic catalog and remediation guide.

## Adapter Guides
- [ASP.NET Core](Adapters/AspNetCore.md) - Request locale middleware, precedence, pseudo-locale gating, `HttpContext` extensions, and UTF-8 RFC 9457 `LocalizedProblemDetailsWriter`.
- [Pipelines (`Beskar.Pipelines`)](Adapters/Pipelines.md) - `CatalogPipelineLocalizer`, `LanguageOptions` sync, `LocalizedPipelineErrors`, and `PipelineContext` extensions.
- [Audit (`Beskar.Audit`)](Adapters/Audit.md) - `IAuditTemplateOverrideProvider`, zero-reflection `LocalizedAuditRecordFormatter` with payload upcasting, and coverage checks.
- [Pages (`Beskar.Pages`)](Adapters/Pages.md) - Exact-match localized route prefix parsing, `LocalizedPageContext`, canonical and `hreflang` SEO links, and XSS-safe UTF-8 HTML writers.
