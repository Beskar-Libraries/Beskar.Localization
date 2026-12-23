# Pages Adapter (`Beskar.Localization.Pages`)

`Beskar.Localization.Pages` provides zero-reflection UTF-8/UTF-16 HTML localization, SEO `hreflang` and canonical link generation, RTL direction metadata, and localized URL prefix routing for `Beskar.Pages`, static site generators, and SSR frameworks.

## Registration

```csharp
services
   .AddBeskarLocalization()
   .AddCatalog(WebMessages.Instance)
   .AddPagesLocalization(
      omitDefaultLocalePrefix: true,
      baseOrigin: "https://docs.beskar.dev");
```

## Exact-Match Localized Route Resolution

`LocalizedRouteResolver.ParsePath(...)` matches only exact normalized locales present in `SupportedLocales`, ensuring content slugs such as `/en-guide/intro` or `/de-overview` are never accidentally stripped as locale prefixes:

```csharp
var (locale, logicalPath, hadPrefix) = routeResolver.ParsePath("/de/docs/getting-started");
// locale == de, logicalPath == "/docs/getting-started", hadPrefix == true

var pageContext = routeResolver.CreatePageContext("/ar/docs/getting-started", formatter);
// pageContext.HtmlLang == "ar", pageContext.HtmlDir == "rtl"
// pageContext.CanonicalUrl == "https://docs.beskar.dev/ar/docs/getting-started"
```

`BuildAlternateLinks(...)` automatically emits `x-default` and excludes synthetic pseudo-locales (`LocaleTag.IsPseudoLocale`) by default.

## XSS-Safe UTF-8 HTML Streaming

`HtmlEscapedLocalizationWriter` streams directly into `IBufferWriter<byte>` (or `IBufferWriter<char>`), escaping untrusted placeholder values with `TextEscapeMode.Html` or `TextEscapeMode.HtmlAttribute`:

```csharp
HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(writer, pageContext.Locale);
HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(writer, pageContext.CanonicalUrl);
HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(writer, pageContext.AlternateLinks);
pageContext.WriteHtmlSafeUtf8(
   writer,
   WebMessages.Keys.PagesSubtitle,
   [LocalizationArgument.String("name", untrustedInput)]);
```
