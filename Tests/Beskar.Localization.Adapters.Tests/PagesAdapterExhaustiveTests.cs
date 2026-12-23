using System.Buffers;
using System.Globalization;
using System.Text;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Pages;
using Beskar.Localization.Runtime;

namespace Beskar.Localization.Adapters.Tests;

public sealed class PagesAdapterExhaustiveTests
{
   private static readonly LocaleTag[] RouteLocales =
   [
      LocaleTag.Parse("en", CultureInfo.InvariantCulture),
      LocaleTag.Parse("de", CultureInfo.InvariantCulture),
      LocaleTag.Parse("de-AT", CultureInfo.InvariantCulture),
      LocaleTag.Parse("zh-Hans-CN", CultureInfo.InvariantCulture),
      LocaleTag.Parse("ar", CultureInfo.InvariantCulture),
      LocaleTag.Parse("qps-ploc", CultureInfo.InvariantCulture)
   ];

   [Test]
   public async Task ValidatesNullAndControlCharGuardsAcrossPagesAdapter()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);
      var buf = new ArrayBufferWriter<byte>(64);
      var charBuf = new ArrayBufferWriter<char>(64);

      await Assert.That(() => new LocalizedRouteResolver(null!, LocaleTag.English)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizedRouteResolver(RouteLocales, LocaleTag.English, baseOrigin: "https://a\0.dev")).Throws<ArgumentException>();
      await Assert.That(() => new LocalizedRouteResolver(RouteLocales, LocaleTag.English, baseOrigin: "https://a\t.dev")).Throws<ArgumentException>();
      await Assert.That(() => new LocalizedRouteResolver(RouteLocales, LocaleTag.English, baseOrigin: "https://a\x7F.dev")).Throws<ArgumentException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).AddPagesLocalization()).Throws<ArgumentNullException>();

      var resolver = new LocalizedRouteResolver(RouteLocales, LocaleTag.Empty);
      await Assert.That(resolver.DefaultLocale).IsEqualTo(LocaleTag.English);
      await Assert.That(() => resolver.CreatePageContext("/", null!)).Throws<ArgumentNullException>();

      await Assert.That(() => new LocalizedPageContext(LocaleTag.English, "", [], formatter)).Throws<ArgumentException>();
      await Assert.That(() => new LocalizedPageContext(LocaleTag.English, "   ", [], formatter)).Throws<ArgumentException>();
      await Assert.That(() => new LocalizedPageContext(LocaleTag.English, "https://a.dev/", null!, formatter)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizedPageContext(LocaleTag.English, "https://a.dev/", [], null!)).Throws<ArgumentNullException>();

      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(null!, LocaleTag.English)).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(null!, "https://a.dev/".AsSpan())).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(null!, [])).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(buf, null!)).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteHtmlSafe(null!, formatter, LocaleTag.English, "k")).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteHtmlSafe(charBuf, null!, LocaleTag.English, "k")).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(null!, formatter, LocaleTag.English, "k")).Throws<ArgumentNullException>();
      await Assert.That(() => HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(buf, null!, LocaleTag.English, "k")).Throws<ArgumentNullException>();
   }

   [Test]
   [Arguments("", "en", "/", false)]
   [Arguments("   ", "en", "/", false)]
   [Arguments("/", "en", "/", false)]
   [Arguments("/de", "de", "/", true)]
   [Arguments("/de/", "de", "/", true)]
   [Arguments("/DE/docs", "de", "/docs", true)]
   [Arguments("/de_at/docs/", "de-AT", "/docs/", true)]
   [Arguments("/zh_Hans_CN/guide?p=1#top", "zh-Hans-CN", "/guide?p=1#top", true)]
   [Arguments("de/docs", "de", "/docs", true)]
   [Arguments("docs/intro", "en", "/docs/intro", false)]
   [Arguments("//de/docs", "en", "//de/docs", false)]
   [Arguments("/de?a=1", "en", "/de?a=1", false)]
   [Arguments("/de#sec", "en", "/de#sec", false)]
   [Arguments("/de-CH/docs", "en", "/de-CH/docs", false)]
   [Arguments("/de-overview", "en", "/de-overview", false)]
   [Arguments("/en-guide/intro", "en", "/en-guide/intro", false)]
   public async Task ParsesAllRoutePathShapesAccurately(
      string requestPath,
      string expectedLocale,
      string expectedLogicalPath,
      bool expectedExplicit)
   {
      var resolver = new LocalizedRouteResolver(RouteLocales, RouteLocales[0]);
      var parsed = resolver.ParsePath(requestPath);

      await Assert.That(parsed.Locale.Canonical).IsEqualTo(expectedLocale);
      await Assert.That(parsed.LogicalPath).IsEqualTo(expectedLogicalPath);
      await Assert.That(parsed.HadExplicitLocalePrefix).IsEqualTo(expectedExplicit);
   }

   [Test]
   [Arguments("/de/\0bad")]
   [Arguments("/de/\tbad")]
   [Arguments("/de/\rbad")]
   [Arguments("/de/\nbad")]
   [Arguments("/de/\u007Fbad")]
   public async Task RejectsControlCharsInParsePathAndBuildLocalizedUrl(string badPath)
   {
      var resolver = new LocalizedRouteResolver(RouteLocales, RouteLocales[0]);

      await Assert.That(() => resolver.ParsePath(badPath)).Throws<ArgumentException>();
      await Assert.That(() => resolver.BuildLocalizedUrl(RouteLocales[1], badPath)).Throws<ArgumentException>();
   }

   [Test]
   [Arguments("en", "/", true, true, "https://beskar.dev/")]
   [Arguments("en", "/", false, true, "https://beskar.dev/en/")]
   [Arguments("en", "/docs", true, false, "/docs")]
   [Arguments("en", "docs/", false, false, "/en/docs/")]
   [Arguments("de", "/", true, false, "/de/")]
   [Arguments("de", "", true, true, "https://beskar.dev/de/")]
   [Arguments("zh-Hans-CN", "/docs?q=1#s", true, true, "https://beskar.dev/zh-hans-cn/docs?q=1#s")]
   [Arguments("", "/docs", true, false, "/docs")]
   public async Task BuildsCanonicalLocalizedUrlsAcrossPrefixAndOriginConfigurations(
      string localeRaw,
      string logicalPath,
      bool omitDefault,
      bool includeOrigin,
      string expectedUrl)
   {
      var resolver = new LocalizedRouteResolver(RouteLocales, RouteLocales[0], omitDefault, "  https://beskar.dev///  ");
      var locale = string.IsNullOrEmpty(localeRaw) ? LocaleTag.Empty : LocaleTag.Parse(localeRaw, CultureInfo.InvariantCulture);

      var url = resolver.BuildLocalizedUrl(locale, logicalPath, includeOrigin);

      await Assert.That(url).IsEqualTo(expectedUrl);
   }

   [Test]
   public async Task BuildsAlternateLinksForEmptySupportedLocalesAndCasingParity()
   {
      var emptyResolver = new LocalizedRouteResolver([], LocaleTag.English, omitDefaultLocalePrefix: true, baseOrigin: "https://beskar.dev");
      var emptyLinks = emptyResolver.BuildAlternateLinks("/docs");

      await Assert.That(emptyLinks.Count).IsEqualTo(1);
      await Assert.That(emptyLinks[0].HrefLang).IsEqualTo("x-default");
      await Assert.That(emptyLinks[0].IsDefault).IsTrue();
      await Assert.That(emptyLinks[0].Href).IsEqualTo("https://beskar.dev/docs");

      var resolver = new LocalizedRouteResolver(RouteLocales, RouteLocales[0], omitDefaultLocalePrefix: true, baseOrigin: "https://beskar.dev");
      var links = resolver.BuildAlternateLinks("/docs", includeOrigin: false, excludePseudoLocales: false);

      var zhLink = links.Single(static l => l.HrefLang == "zh-Hans-CN");
      var pseudoLink = links.Single(static l => l.HrefLang == "qps-Ploc");

      await Assert.That(zhLink.Href).IsEqualTo("/zh-hans-cn/docs");
      await Assert.That(zhLink.IsDefault).IsFalse();
      await Assert.That(pseudoLink.Href).IsEqualTo("/qps-ploc/docs");
      await Assert.That(links[^1].HrefLang).IsEqualTo("x-default");
   }

   [Test]
   public async Task ExercisesHtmlEscapedWriterAndLocalizedPageContextFormatAndAttributeModes()
   {
      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("en", AdapterCatalog.Keys.PagesGreeting, "Hi {name}!", scopeId: "tenant-a");
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, overrideProvider: overrides);

      var emptyLocaleOpen = new ArrayBufferWriter<byte>(64);
      HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(emptyLocaleOpen, LocaleTag.Empty);
      await Assert.That(Encoding.UTF8.GetString(emptyLocaleOpen.WrittenSpan)).IsEqualTo("<html lang=\"en\" dir=\"ltr\">");

      var rtlOpen = new ArrayBufferWriter<byte>(64);
      HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(rtlOpen, LocaleTag.Parse("qps-plocm", CultureInfo.InvariantCulture));
      await Assert.That(Encoding.UTF8.GetString(rtlOpen.WrittenSpan)).IsEqualTo("<html lang=\"qps-plocm\" dir=\"rtl\">");

      var emptyAltBuf = new ArrayBufferWriter<byte>(32);
      HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(emptyAltBuf, []);
      await Assert.That(emptyAltBuf.WrittenCount).IsEqualTo(0);

      var dangerousAltBuf = new ArrayBufferWriter<byte>(256);
      HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(
         dangerousAltBuf,
         [new AlternateLocaleLink("en\"'<>", "https://a.dev/?x=1&y='2'\r\n", false)]);
      var dangerousAlt = Encoding.UTF8.GetString(dangerousAltBuf.WrittenSpan);
      await Assert.That(dangerousAlt).Contains("hreflang=\"en&quot;&#39;&lt;&gt;\"");
      await Assert.That(dangerousAlt).Contains("href=\"https://a.dev/?x=1&amp;y=&#39;2&#39;&#13;&#10;\"");

      var pageCtx = new LocalizedPageContext(LocaleTag.Empty, "https://beskar.dev/", [], formatter, "   ");
      await Assert.That(pageCtx.Locale).IsEqualTo(LocaleTag.English);
      await Assert.That(pageCtx.Direction).IsEqualTo(TextDirection.LeftToRight);
      await Assert.That(pageCtx.HtmlLang).IsEqualTo("en");
      await Assert.That(pageCtx.HtmlDir).IsEqualTo("ltr");
      await Assert.That(pageCtx.ScopeId).IsNull();

      var scopedPageCtx = new LocalizedPageContext(
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         "https://beskar.dev/",
         [],
         formatter,
         "tenant-a");

      var htmlPayload = "'\"<>&\r\n🚀" + new string('a', 600);
      var formattedHtml = scopedPageCtx.Format(AdapterCatalog.Keys.PagesGreeting, [LocalizationArgument.String("name", htmlPayload)], TextEscapeMode.Html);
      var formattedAttr = scopedPageCtx.Format(AdapterCatalog.Keys.PagesGreeting, [LocalizationArgument.String("name", htmlPayload)], TextEscapeMode.HtmlAttribute);
      var formattedNone = scopedPageCtx.Format(AdapterCatalog.Keys.PagesGreeting, [LocalizationArgument.String("name", "<b>Raw</b>")], TextEscapeMode.None);

      await Assert.That(formattedHtml).StartsWith("Hi &#39;&quot;&lt;&gt;&amp;\r\n🚀");
      await Assert.That(formattedAttr).StartsWith("Hi &#39;&quot;&lt;&gt;&amp;&#13;&#10;🚀");
      await Assert.That(formattedNone).IsEqualTo("Hi <b>Raw</b>!");

      var utf8AttrBuf = new ArrayBufferWriter<byte>(1024);
      var wroteAttr = scopedPageCtx.WriteHtmlSafeUtf8(utf8AttrBuf, AdapterCatalog.Keys.PagesGreeting, [LocalizationArgument.String("name", htmlPayload)], isAttribute: true);
      await Assert.That(wroteAttr).IsTrue();
      await Assert.That(Encoding.UTF8.GetString(utf8AttrBuf.WrittenSpan)).IsEqualTo(formattedAttr);

      var missCharBuf = new ArrayBufferWriter<char>(32);
      var missUtf8Buf = new ArrayBufferWriter<byte>(32);
      await Assert.That(HtmlEscapedLocalizationWriter.WriteHtmlSafe(missCharBuf, formatter, LocaleTag.Empty, "no.such.key")).IsFalse();
      await Assert.That(HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(missUtf8Buf, formatter, LocaleTag.Empty, "no.such.key")).IsFalse();
   }
}
