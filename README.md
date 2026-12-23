<p align="center">
   <img src="https://raw.githubusercontent.com/Beskar-Libraries/Beskar.Localization/main/Resources/banner.png" alt="Beskar.Localization" width="100%" />
</p>
<p align="center">
   Fast, <code>.NET 11</code> native, compile-time strongly-typed localization engine.<br/>
   Compiles JSON and GNU Gettext PO catalogs via Roslyn into zero-allocation <code>IBufferWriter&lt;char&gt;</code> and UTF-8 <code>IBufferWriter&lt;byte&gt;</code> methods with CLDR TR35 plural rules, ICU MessageFormat, RFC 9110 <code>Accept-Language</code> span negotiation, and build-time diagnostics.<br/>
   NativeAOT-ready with first-party adapters for ASP.NET Core, <code>Beskar.Pipelines</code>, <code>Beskar.Audit</code>, and <code>Beskar.Pages</code>.<br/><br/>
   <a href="#about">About</a>
   ·
   <a href="#nuget-packages-overview">NuGet Packages</a>
   ·
   <a href="#quick-start">Quick Start</a>
   ·
   <a href="#roslyn-source-generator">Source Generator</a>
   ·
   <a href="#adapters-overview">Adapters</a>
   ·
   <a href="#examples">Examples</a>
   ·
   <a href="#documentation">Documentation</a>
   ·
   <a href="#performance-benchmarks">Performance</a>
</p>
<br/>

---
<br/>

![.NET 11](https://img.shields.io/badge/.NET-11.0-blueviolet)
![Code Poetry](https://img.shields.io/badge/code-is_poetry-orange)
![Issues](https://img.shields.io/github/issues/Beskar-Libraries/Beskar.Localization)
![Repo Size](https://img.shields.io/github/repo-size/Beskar-Libraries/Beskar.Localization.svg)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](https://raw.githubusercontent.com/Beskar-Libraries/Beskar.Localization/main/LICENSE.md)

## About

- Built for **.NET 11**, reflection-free, trim-safe, and NativeAOT-ready.
- **Zero-allocation hot paths**: `0.93 ns` (`0 B`) static literal lookup, `3.14 ns` (`0 B`) compile-time `IBufferWriter<char>` formatting (**11.3x faster** than dictionary + `string.Format`), `6.46 ns` (`0 B`) direct UTF-8 `IBufferWriter<byte>` formatting, `12.54 ns` (`0 B`) CLDR Polish cardinal plural evaluation, and `157 ns` (`0 B`) RFC 9110 `Accept-Language` span negotiation.
- **Compile-time safety**: `Beskar.Localization.Generator` parses JSON and GNU Gettext PO `<AdditionalFiles>` at build time, emitting strongly-typed methods, nested key groups, UTF-8 encoders, and diagnostics **`BLOC001`-`BLOC018`** for missing keys, placeholder mismatches, type conflicts, invalid BCP-47 tags, or malformed ICU syntax.
- **Full CLDR & ICU support**: CLDR TR35 cardinal and ordinal plural rules across 40+ languages (including Polish 4-form and Arabic 6-form rules), ICU `plural` (`offset:N`, `=N`, `#`), `select`, `selectordinal`, typed formatters, RTL direction metadata, and synthetic pseudo-locales (`qps-ploc`, `qps-plocm`).
- **Runtime flexibility**: Hot per-tenant template overrides (`ILocalizationOverrideProvider`), runtime JSON/PO loading (`RuntimeLocalizationCatalog`), HTML/attribute/JSON/URL escaping, `AmbientLocalizationContextAccessor`, and OpenTelemetry `Meter("Beskar.Localization")` counters.

---

## NuGet Packages Overview

| Package / Project | Description | NuGet Link |
| :--- | :--- | :--- |
| **Beskar.Localization** | Core runtime engine (`AcceptLanguageNegotiator`, `CldrPluralRules`, `LocalizationBufferWriter`, `RuntimeLocalizationCatalog`, `DefaultLocalizationFormatter`, `InMemoryLocalizationOverrideProvider`, DI builders, OpenTelemetry metrics) plus bundled Roslyn source generator. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.svg)](https://www.nuget.org/packages/Beskar.Localization/) |
| **Beskar.Localization.Contracts** | Lightweight zero-dependency contracts: `LocaleTag`, `LocalizationKey`, `LocalizationArgument`, `LocalizedMessage`, `PluralOperands`, `[FastEnum]` enums, `[LocalizationCatalog]` / `[LocalizationFallback]` / `[LocalizationAlias]` attributes, and core interfaces. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.Contracts.svg)](https://www.nuget.org/packages/Beskar.Localization.Contracts/) |
| **Beskar.Localization.AspNetCore** | Zero-reflection ASP.NET Core `LocalizationMiddleware` (query, cookie, override header, RFC 9110 `Accept-Language`, pseudo-locale gating, `Content-Language`, `Vary: Accept-Language`), `HttpContext` extensions, and buffered UTF-8 RFC 9457 `LocalizedProblemDetailsWriter`. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.AspNetCore.svg)](https://www.nuget.org/packages/Beskar.Localization.AspNetCore/) |
| **Beskar.Localization.Pipelines** | `Beskar.Pipelines` adapter supplying catalog-backed `CatalogPipelineLocalizer`, `LanguageOptions` synchronization, all 8 zero-boxing `LocalizedPipelineErrors` factories, and `PipelineContext` locale extensions. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.Pipelines.svg)](https://www.nuget.org/packages/Beskar.Localization.Pipelines/) |
| **Beskar.Localization.Audit** | `Beskar.Audit` adapter bridging catalogs and tenant overrides to `IAuditTemplateOverrideProvider`, zero-reflection `LocalizedAuditRecordFormatter` (with schema upcasting), and `AuditLocalizationCoverageBridge`. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.Audit.svg)](https://www.nuget.org/packages/Beskar.Localization.Audit/) |
| **Beskar.Localization.Pages** | Static-site and SSR HTML localization adapter with XSS-safe UTF-8/UTF-16 writers, `<html lang dir>` tags, canonical and `hreflang` SEO link emitters, exact-match localized URL prefix parsing, and `LocalizedPageContext`. | [![NuGet Version](https://img.shields.io/nuget/v/Beskar.Localization.Pages.svg)](https://www.nuget.org/packages/Beskar.Localization.Pages/) |

---

## Quick Start

### 1. Add JSON or PO Catalog Files as `<AdditionalFiles>`

```xml
<ItemGroup>
   <AdditionalFiles Include="Locales\**\*.json" />
   <AdditionalFiles Include="Locales\**\*.po" />
</ItemGroup>
```

`Locales/AppMessages.en.json`:

```json
{
  "auth": {
    "errors": {
      "invalid_token": "Your session or access token is invalid or expired."
    }
  },
  "cart": {
    "items": "{count, plural, =0{Your cart is empty.} one{You have # item in your cart.} other{You have # items in your cart.}}",
    "total": "Order #{orderId:int} total: {amount:decimal:C} (placed {placedAt:DateTimeOffset:yyyy-MM-dd})."
  }
}
```

### 2. Declare a Partial Catalog Type

```csharp
using Beskar.Localization.Contracts.Attributes;

[LocalizationCatalog(
   BaseName = "AppMessages",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   EmitNestedGroups = true,
   EmitUtf8Methods = true,
   EmitPseudoLocale = true)]
[LocalizationFallback("de-CH", "de")]
public partial class AppMessages;
```

### 3. Format Strongly-Typed Strings or Stream UTF-8 Directly

```csharp
var bound = AppMessages.FromAcceptLanguage("de-CH;q=0.9, en;q=0.5");

// Static literal lookup (0.93 ns, 0 B):
var error = bound.Auth.Errors.InvalidToken();

// Zero-allocation UTF-8 IBufferWriter<byte> streaming:
bound.Cart.WriteTotalUtf8(utf8Writer, orderId: 42, amount: 129.95m, placedAt: DateTimeOffset.UtcNow);

// CLDR Polish 4-form plurals:
var polish = AppMessages.For(AppMessages.Locale.Pl).Cart.Items(23);
```

### 4. Wire Into DI, ASP.NET Core & Beskar Ecosystem

```csharp
builder.Services
   .AddBeskarLocalization(opts => opts.EnablePseudoLocalization = true)
   .AddCatalog(AppMessages.Instance)
   .UseInMemoryOverrides(overrides =>
   {
      overrides.TrySetOverride("en", AppMessages.Keys.AuthErrorsInvalidToken, "Custom tenant message.", scopeId: "tenant-acme");
   })
   .AddAuditLocalization()
   .AddPagesLocalization(omitDefaultLocalePrefix: true, baseOrigin: "https://docs.beskar.dev")
   .AddAspNetCore(opts => opts.AllowPseudoLocales = builder.Environment.IsDevelopment());

builder.Services
   .AddBeskarPipelines()
   .UseBeskarLocalization();

var app = builder.Build();
app.UseBeskarLocalization();
```

---

## Roslyn Source Generator

`Beskar.Localization.Generator` targets `netstandard2.0` (self-contained, zero unpackaged runtime dependencies) and flows automatically when you reference `Beskar.Localization` or any adapter package.

For every `[LocalizationCatalog]` partial type, it generates:
- Nested `Locale` enum, `Keys` string constants, `Instance` (`ILocalizationCatalog`), `FromAcceptLanguage(...)`, and `For(Locale)` / `For(ReadOnlySpan<char>)` bound struct wrappers.
- Strongly-typed `Format*`, `Write*(IBufferWriter<char>, ...)`, and `Write*Utf8(IBufferWriter<byte>, ...)` methods (optionally organized into nested key group structs like `bound.Cart.WriteTotalUtf8(...)`).
- Compile-time CLDR plural and ICU `select` / `selectordinal` branching directly in generated C# with zero runtime template parsing.
- Synthetic `qps-ploc` pseudo-locale entries when `EmitPseudoLocale = true`.
- 18 compile-time diagnostics (**`BLOC001`-`BLOC018`**) validating partial/enclosing types, BCP-47 tags, duplicate keys, missing translations, placeholder name/type parity, required CLDR plural categories, ICU syntax, cyclic fallbacks, and C# identifier collisions.

---

## Adapters Overview

| Package | Integration Target | Highlights |
| :--- | :--- | :--- |
| **`Beskar.Localization.AspNetCore`** | ASP.NET Core / Kestrel | `LocalizationMiddleware` (`?lang` -> cookie -> `X-Lang` -> `Accept-Language`), production pseudo-locale gating (`AllowPseudoLocales = false`), `ScopeIdResolver`, `Content-Language`, RFC 9110 `Vary: Accept-Language`, and pooled UTF-8 RFC 9457 `LocalizedProblemDetailsWriter`. |
| **`Beskar.Localization.Pipelines`** | `Beskar.Pipelines` | `CatalogPipelineLocalizer` (overrides + catalogs + optional built-in fallback), `LanguageOptions` sync, all 8 `LocalizedPipelineErrors` factories, and `PipelineContext` extensions. |
| **`Beskar.Localization.Audit`** | `Beskar.Audit` | `CatalogAuditTemplateOverrideProvider`, zero-reflection `LocalizedAuditRecordFormatter` (with `IAuditUpcasterPipeline` support and tenant `ScopeId` routing), `IAuditBuilder.UseBeskarLocalization()`, and `AuditLocalizationCoverageBridge`. |
| **`Beskar.Localization.Pages`** | `Beskar.Pages` / SSR / SSG | `LocalizedRouteResolver` (exact locale prefix routing without slug hijacking), `LocalizedPageContext`, and `HtmlEscapedLocalizationWriter` (`<html lang dir>`, canonical + `hreflang` links, XSS-safe UTF-8/UTF-16 output). |

---

## Examples

Runnable end-to-end samples live in [`Examples/`](https://github.com/Beskar-Libraries/Beskar.Localization/tree/main/Examples):

- [**Console Showcase**](https://github.com/Beskar-Libraries/Beskar.Localization/tree/main/Examples/Beskar.Localization.Example): JSON and GNU Gettext PO compile-time catalogs, `IBufferWriter<char>` and UTF-8 streaming, English/German/Polish/Arabic CLDR plurals, offset plurals, nested `select`+`plural`, ordinals, pseudo-locales, tenant overrides, and `Pipelines` / `Audit` / `Pages` / `AspNetCore` adapters.
- [**ASP.NET Core Minimal API**](https://github.com/Beskar-Libraries/Beskar.Localization/tree/main/Examples/Beskar.Localization.Example.AspNetCore): Full Kestrel server with `UseBeskarLocalization()`, `X-Tenant-Id` override resolution, direct `HttpResponse.BodyWriter` UTF-8 plural streaming, typed currency formatting, localized RFC 9457 ProblemDetails, and RTL/LTR HTML pages with canonical and `hreflang` links.
- [**Beskar.Audit Compliance Trail**](https://github.com/Beskar-Libraries/Beskar.Localization/tree/main/Examples/Beskar.Localization.Example.Audit): End-to-end `Beskar.Audit` + `Beskar.Localization.Audit` integration featuring source-generated `[AuditEvent]` records, SHA-256 hash chaining, `IAuditBuilder.UseBeskarLocalization()`, per-tenant wording overrides, multi-language re-rendering, translation coverage auditing, and localized CSV export.

---

## Documentation

Detailed reference guides live in [`Documentation/`](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/README.md):

- **Core Guides**
  - [Catalogs & Source Generator](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Core/Catalogs-And-Source-Generator.md)
  - [CLDR Plurals & Negotiation](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Core/Cldr-Plurals-And-Negotiation.md)
  - [Runtime Formatting & Overrides](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Core/Runtime-Formatting-And-Overrides.md)
  - [Diagnostics Reference (`BLOC001`-`BLOC018`)](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Core/Diagnostics-Reference.md)
- **Adapter Guides**
  - [ASP.NET Core](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Adapters/AspNetCore.md)
  - [Pipelines (`Beskar.Pipelines`)](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Adapters/Pipelines.md)
  - [Audit (`Beskar.Audit`)](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Adapters/Audit.md)
  - [Pages (`Beskar.Pages`)](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/Documentation/Adapters/Pages.md)

---

## Performance Benchmarks

Measured with BenchmarkDotNet on `.NET 11.0.0` with `[MemoryDiagnoser]`.

> [!NOTE]
> **Reference Machine:**
> CPU: AMD Ryzen 9 9950X3D2 (16 cores / 32 threads),
> Memory: 64 GB DDR5,
> Runtime: `.NET 11.0.0` (`X64 RyuJIT x86-64-v4`)
>
> **Method:** BenchmarkDotNet `ShortRun` (`[MemoryDiagnoser]`).
> **Reproduce:** Run `dotnet run -c Release -- --job short --memory` inside `Benchmarks/Beskar.Localization.Benchmarks`.

| Operation | Mean | Error | StdDev | Allocated |
| :--- | ---: | ---: | ---: | ---: |
| **Compiled Static Literal** (`FormatStaticError`) | 0.93 ns | 0.19 ns | 0.01 ns | **0 B** |
| **Compiled Greeting (`IBufferWriter<char>`)** | 3.14 ns | 0.97 ns | 0.05 ns | **0 B** |
| **Compiled Greeting (`IBufferWriter<byte>` UTF-8)** | 6.46 ns | 1.57 ns | 0.09 ns | **0 B** |
| **CLDR Polish Cardinal Plural (`SelectCardinal`)** | 12.54 ns | 2.43 ns | 0.13 ns | **0 B** |
| **Baseline Dictionary + `string.Format`** | 35.45 ns | 26.45 ns | 1.45 ns | 56 B |
| **Compiled Polish 4-Form Plural (UTF-8)** | 43.13 ns | 3.18 ns | 0.17 ns | **0 B** |
| **`Accept-Language` Negotiation (UTF-16 span)** | 157.35 ns | 107.86 ns | 5.91 ns | **0 B** |
| **`Accept-Language` Negotiation (UTF-8 span)** | 177.65 ns | 31.16 ns | 1.71 ns | **0 B** |

---

## Key Aspects

- **Zero Reflection & NativeAOT**: All compile-time catalog dispatch, runtime formatting, JSON/PO parsing, and adapter integrations operate without runtime reflection, dynamic code generation, or argument boxing.
- **Strict Incremental Roslyn Caching**: Generator pipeline models are immutable value-equatable specs (`readonly record struct` + `SequenceArray<T>`), isolating per-catalog incremental steps so unrelated C# edits stay cached.
- **Security & Boundary Hardening**: Built-in HTML, HTML attribute, JSON string, and RFC 3986 URL escaping; control-character rejection on untrusted HTTP headers, query values, cookies, and routes; `MaxOutputLength` caps on runtime templates; and opt-in pseudo-locale gating for HTTP endpoints.
- **Built on `Beskar.Memory`**: Uses `SpanOwner<T>`, `ObjectPool<T>`, and `[FastEnum]` throughout rather than reinventing pooling or enum boilerplate.

---

## License

Beskar.Localization is free and open-source software licensed under the [MIT License](https://github.com/Beskar-Libraries/Beskar.Localization/blob/main/LICENSE.md).

Disclaimer: Beskar.Localization is an independent, free, open-source software project and is not affiliated with, endorsed by, or sponsored by The Walt Disney Company or Lucasfilm Ltd.
