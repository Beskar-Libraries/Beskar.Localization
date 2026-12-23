using System.Buffers;
using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Formatting;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Parsers;
using Beskar.Localization.Runtime;
using Beskar.Localization.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Tests;

public sealed class NegotiationAndRuntimeEdgeCaseTests
{
   [Test]
   public async Task HandlesPrefixExtensionFallbackWhenFirstSiblingLocaleIsExcludedWithZeroQuality()
   {
      LocaleTag[] supported =
      [
         LocaleTag.Parse("en-US", CultureInfo.InvariantCulture),
         LocaleTag.Parse("en-GB", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture)
      ];

      var result = AcceptLanguageNegotiator.Negotiate("en-US;q=0, en;q=0.8, de;q=0.5", supported, supported[2]);
      await Assert.That(result.Canonical).IsEqualTo("en-GB");

      var wildcardOverride = AcceptLanguageNegotiator.Negotiate("*;q=0, de;q=0.5", supported, supported[0]);
      await Assert.That(wildcardOverride.Canonical).IsEqualTo("de");

      var excludeDeWildcard = AcceptLanguageNegotiator.Negotiate("de;q=0, *;q=0.5", supported, supported[2]);
      await Assert.That(excludeDeWildcard.Canonical).IsEqualTo("en-US");
   }

   [Test]
   public async Task RejectsUtf8ControlCharactersPastMaxHeaderLengthAndMalformedQualityTokens()
   {
      LocaleTag[] supported =
      [
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture),
         LocaleTag.Parse("he", CultureInfo.InvariantCulture),
         LocaleTag.Parse("id", CultureInfo.InvariantCulture),
         LocaleTag.Parse("nb", CultureInfo.InvariantCulture)
      ];

      var paddedEvil = new string(' ', 2100) + "de\r\nX-Evil: 1";
      var paddedEvilUtf8 = Encoding.ASCII.GetBytes(paddedEvil);

      await Assert.That(AcceptLanguageNegotiator.TryNegotiate(paddedEvil.AsSpan(), supported, out _)).IsFalse();
      await Assert.That(AcceptLanguageNegotiator.TryNegotiateUtf8(paddedEvilUtf8, supported, out _)).IsFalse();

      var dupQ = AcceptLanguageNegotiator.Negotiate("de;q=0.9;q=0.8, en;q=0.5", supported, supported[0]);
      var bareQ = AcceptLanguageNegotiator.Negotiate("de;q, en;q=0.5", supported, supported[0]);
      var exactOne = AcceptLanguageNegotiator.Negotiate("de;q=1.000, en;q=0.9", supported, supported[0]);
      var legacyHe = AcceptLanguageNegotiator.Negotiate("iw;q=0.9, en;q=0.5", supported, supported[0]);
      var legacyId = AcceptLanguageNegotiator.Negotiate("in;q=0.9, en;q=0.5", supported, supported[0]);
      var legacyNb = AcceptLanguageNegotiator.Negotiate("no;q=0.9, en;q=0.5", supported, supported[0]);

      await Assert.That(dupQ.Canonical).IsEqualTo("en");
      await Assert.That(bareQ.Canonical).IsEqualTo("en");
      await Assert.That(exactOne.Canonical).IsEqualTo("de");
      await Assert.That(legacyHe.Canonical).IsEqualTo("he");
      await Assert.That(legacyId.Canonical).IsEqualTo("id");
      await Assert.That(legacyNb.Canonical).IsEqualTo("nb");

      KeyValuePair<string, string>[] cyclicFallbacks =
      [
         new("fr-ch", "fr-be"),
         new("fr-be", "fr-ch")
      ];

      var cycleSafe = AcceptLanguageNegotiator.Negotiate("fr-CH", supported, supported[0], customFallbacks: cyclicFallbacks);
      await Assert.That(cycleSafe.Canonical).IsEqualTo("en");
   }

   [Test]
   public async Task FormatsNestedPluralSelectHashLargeInt64AndEnforcesEscapedOutputBudget()
   {
      var nestedTemplate = "{count, plural, offset:1 one{{gender, select, female{She + # other} other{He + # other}}} other{{gender, select, female{She + # others} other{He + # others}}}}";
      var nestedResult = RuntimeMessageFormatter.FormatToString(
         nestedTemplate,
         "en",
         [
            LocalizationArgument.Int32("count", 5),
            LocalizationArgument.String("gender", "female")
         ]);

      await Assert.That(nestedResult).IsEqualTo("She + 4 others");

      var maxLongResult = RuntimeMessageFormatter.FormatToString(
         "{count, plural, other{# items}}",
         "en",
         [LocalizationArgument.Int64("count", long.MaxValue)]);

      await Assert.That(maxLongResult).IsEqualTo("9,223,372,036,854,775,807 items");

      var decimalScaleResult = RuntimeMessageFormatter.FormatToString(
         "{count, plural, other{# kg}}",
         "en",
         [LocalizationArgument.Decimal("count", 1.50m)]);

      await Assert.That(decimalScaleResult).IsEqualTo("1.50 kg");

      var ampPayload = new string('&', 50);
      var escapedCapped = RuntimeMessageFormatter.FormatToString(
         "{x}",
         "en",
         [LocalizationArgument.String("x", ampPayload)],
         TextEscapeMode.Html,
         maxOutputLength: 64);

      await Assert.That(escapedCapped.Length).IsLessThanOrEqualTo(64);
   }

   [Test]
   public async Task EscapesHtmlAttributesJsonControlCharsAndUnicodeUrlsInCharAndUtf8()
   {
      var charBuf = new ArrayBufferWriter<char>(128);
      var utf8Buf = new ArrayBufferWriter<byte>(128);

      LocalizationBufferWriter.WriteText(charBuf, "a\rb\nc\"'&<>", TextEscapeMode.HtmlAttribute);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, "a\rb\nc\"'&<>"u8, TextEscapeMode.HtmlAttribute);

      var expectedAttr = "a&#13;b&#10;c&quot;&#39;&amp;&lt;&gt;";
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo(expectedAttr);
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo(expectedAttr);

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteText(charBuf, "ctrl\u0001\t\b\f", TextEscapeMode.JsonString);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, "ctrl\x01\t\b\f"u8, TextEscapeMode.JsonString);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("ctrl\\u0001\\t\\b\\f");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("ctrl\\u0001\\t\\b\\f");

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteText(charBuf, "safe-123_~.🚀/x", TextEscapeMode.UrlComponent);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, Encoding.UTF8.GetBytes("safe-123_~.🚀/x"), TextEscapeMode.UrlComponent);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("safe-123_~.%F0%9F%9A%80%2Fx");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("safe-123_~.%F0%9F%9A%80%2Fx");
   }

   [Test]
   public async Task PreservesValidHtmlAndJsonEscapesDuringPseudoLocalizationAndDefaultTextFallback()
   {
      var registry = new CompositeLocalizationCatalogRegistry([TestCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions
      {
         EnablePseudoLocalization = true,
         EscapeMode = TextEscapeMode.Html
      });

      var pseudoHtml = formatter.Format("qps-ploc", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "<script>x</script>")]);
      await Assert.That(pseudoHtml).Contains("&lt;script&gt;");
      await Assert.That(pseudoHtml).DoesNotContain("<script>");

      var fallbackMsg = new LocalizedMessage(new LocalizationKey("unknown.key"), "Hi {user}", [LocalizationArgument.String("user", "<b>Ada</b>")]);
      var fallbackFormatted = formatter.Format("en", fallbackMsg);
      await Assert.That(fallbackFormatted).IsEqualTo("Hi &lt;b&gt;Ada&lt;/b&gt;");

      var throwingFormatter = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions
      {
         MissingKeyBehavior = MissingKeyBehavior.Throw
      });

      await Assert.That(() => throwingFormatter.Format("en", "missing.key")).Throws<KeyNotFoundException>();
   }

   [Test]
   public async Task PreventsTenantScopeDelimiterInjectionAndSupportsUpdatesAndRemovalInOverrideProvider()
   {
      var provider = new InMemoryLocalizationOverrideProvider(maxEntries: 2);

      await Assert.That(() => new InMemoryLocalizationOverrideProvider(0)).Throws<ArgumentOutOfRangeException>();

      await Assert.That(provider.TrySetOverride("en", "k", "TenantA", scopeId: "a")).IsTrue();
      await Assert.That(provider.TrySetOverride("en", "k", "TenantEvil", scopeId: "a\u001Fen")).IsTrue();
      await Assert.That(provider.TrySetOverride("en", "k", "TenantAUpdated", scopeId: "a")).IsTrue();
      await Assert.That(provider.Count).IsEqualTo(2);

      var foundA = provider.TryGetOverride("en", "k", "a", out var valA);
      var foundEvil = provider.TryGetOverride("en", "k", "a\u001Fen", out var valEvil);
      var foundSpoof = provider.TryGetOverride("en", "en\u001Fk", "a", out _);

      await Assert.That(foundA).IsTrue();
      await Assert.That(valA).IsEqualTo("TenantAUpdated");
      await Assert.That(foundEvil).IsTrue();
      await Assert.That(valEvil).IsEqualTo("TenantEvil");
      await Assert.That(foundSpoof).IsFalse();

      await Assert.That(provider.RemoveOverride("en", "k", "a")).IsTrue();
      await Assert.That(provider.Count).IsEqualTo(1);
      await Assert.That(provider.TrySetOverride("fr", "other", "Bonjour")).IsTrue();

      provider.Clear();
      await Assert.That(provider.Count).IsEqualTo(0);
   }

   [Test]
   public async Task ParsesBomJsonNestedValueObjectsConsecutivePoEntriesAndAccurateRuntimeCoverage()
   {
      var rawJson = """
      {
        "metric": {
          "value": {
            "label": "Amount",
            "unit": "EUR"
          }
        },
        "title": "Dashboard"
      }
      """;
      var bomJsonBytes = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes(rawJson)).ToArray();
      var jsonEntries = JsonCatalogParser.Parse(bomJsonBytes);

      await Assert.That(jsonEntries.ContainsKey("metric.value.label")).IsTrue();
      await Assert.That(jsonEntries["metric.value.unit"].Template).IsEqualTo("EUR");
      await Assert.That(jsonEntries["title"].Template).IsEqualTo("Dashboard");

      var poText = """
      msgctxt "nav"
      msgid "home"
      msgstr "Home"
      msgctxt "nav"
      msgid "about"
      msgstr "About"
      """;
      var poEntries = PoCatalogParser.Parse(poText.AsSpan(), "en", out _);

      await Assert.That(poEntries["nav.home"].Template).IsEqualTo("Home");
      await Assert.That(poEntries["nav.about"].Template).IsEqualTo("About");

      var runtimeCatalog = RuntimeLocalizationCatalog.FromStrings(
         "CoverageTest",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string> { ["k1"] = "One", ["k2"] = "Two" },
            ["de"] = new Dictionary<string, string> { ["k1"] = "Eins", ["extra1"] = "X", ["extra2"] = "Y" },
            ["de-CH"] = new Dictionary<string, string> { ["k1"] = "Eis", ["k2"] = "Zwei" }
         },
         customFallbacks: new Dictionary<string, string> { ["de-CH"] = "de-AT" });

      var deDescriptor = runtimeCatalog.LocaleDescriptors.Single(static d => d.Tag.Normalized == "de");
      var deChDescriptor = runtimeCatalog.LocaleDescriptors.Single(static d => d.Tag.Normalized == "de-ch");
      var report = runtimeCatalog.GetCoverageReport();

      await Assert.That(deDescriptor.TotalKeys).IsEqualTo(2);
      await Assert.That(deDescriptor.TranslatedKeys).IsEqualTo(1);
      await Assert.That(deDescriptor.CoveragePercent).IsEqualTo(50.0);
      await Assert.That(deChDescriptor.FallbackChain.Any(static t => t.Normalized == "de-at")).IsTrue();
      await Assert.That(report.IsComplete).IsFalse();
      await Assert.That(report.MissingKeysByLocale[LocaleTag.Parse("de", CultureInfo.InvariantCulture)]).Contains("k2");
   }

   [Test]
   public async Task ComposesModularDiRegistrationsWithoutWipingOptionsOrDuplicatingCatalogs()
   {
      var services = new ServiceCollection();
      services
         .AddBeskarLocalization(o =>
         {
            o.EnablePseudoLocalization = true;
            o.MissingKeyBehavior = MissingKeyBehavior.ReturnBracketedKey;
         })
         .AddCatalog(TestCatalog.Instance);

      services
         .AddBeskarLocalization()
         .AddCatalog(TestCatalog.Instance)
         .AddCatalog(PoCatalog.Instance);

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var options = sp.GetRequiredService<LocalizationFormattingOptions>();
      var registry = sp.GetRequiredService<ILocalizationCatalogRegistry>();

      await Assert.That(options.EnablePseudoLocalization).IsTrue();
      await Assert.That(options.MissingKeyBehavior).IsEqualTo(MissingKeyBehavior.ReturnBracketedKey);
      await Assert.That(registry.Catalogs.Count).IsEqualTo(2);
   }

   [Test]
   public async Task ExercisesLocalizationArgumentFromObjectBufferGrowLoopIcuMappingsAndDynamicCatalogFormatting()
   {
      var dt = new DateTime(2026, 12, 23, 14, 30, 0, DateTimeKind.Utc);
      var dto = new DateTimeOffset(2026, 12, 23, 14, 30, 0, TimeSpan.Zero);
      var dOnly = new DateOnly(2026, 12, 23);
      var tOnly = new TimeOnly(14, 30, 0);
      var guid = Guid.Parse("12345678-1234-1234-1234-1234567890ab", CultureInfo.InvariantCulture);

      LocalizationArgument[] args =
      [
         LocalizationArgument.FromObject("n", null),
         LocalizationArgument.FromObject("s", "txt"),
         LocalizationArgument.FromObject("i", 5),
         LocalizationArgument.FromObject("l", 10L),
         LocalizationArgument.FromObject("d", 2.5),
         LocalizationArgument.FromObject("f", 1.5f),
         LocalizationArgument.FromObject("m", 9.99m),
         LocalizationArgument.FromObject("dt", dt),
         LocalizationArgument.FromObject("dto", dto),
         LocalizationArgument.FromObject("do", dOnly),
         LocalizationArgument.FromObject("to", tOnly),
         LocalizationArgument.FromObject("g", guid),
         LocalizationArgument.FromObject("b", true),
         LocalizationArgument.FromObject("u", new Uri("https://beskar.dev"))
      ];

      await Assert.That(args[0].StringValue).IsEqualTo(string.Empty);
      await Assert.That(args[2].TryGetPluralOperands(out var opInt)).IsTrue();
      await Assert.That(opInt.IntegerDigits).IsEqualTo(5UL);
      await Assert.That(args[1].TryGetDouble(out _)).IsFalse();
      await Assert.That(LocalizationArgument.String("num", "42.5").TryGetDouble(out var parsedDbl)).IsTrue();
      await Assert.That(parsedDbl).IsEqualTo(42.5);
      await Assert.That(args[13].ObjectValue).IsNotNull();

      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("number", "::F3").ToString()).IsEqualTo("F3");
      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("number", "currency").ToString()).IsEqualTo("C");
      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("number", "percent").ToString()).IsEqualTo("P0");
      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("number", "integer").ToString()).IsEqualTo("N0");
      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("date", "long").ToString()).IsEqualTo("D");
      await Assert.That(LocalizationBufferWriter.MapIcuFormatSpecifier("time", "medium").ToString()).IsEqualTo("T");

      var unresolved = RuntimeMessageFormatter.FormatToString("Hello {missing} and {Name} {unclosed", "en", [LocalizationArgument.String("name", "Ada")]);
      await Assert.That(unresolved).IsEqualTo("Hello {missing} and Ada {unclosed");

      var dynamicChar = new ArrayBufferWriter<char>(128);
      var dynamicUtf8 = new ArrayBufferWriter<byte>(128);
      var catalog = TestCatalog.Instance;

      var okChar = catalog.TryFormat("de", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "Ada")], dynamicChar);
      var okUtf8 = catalog.TryFormatUtf8("de", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "Ada")], dynamicUtf8);

      await Assert.That(okChar).IsTrue();
      await Assert.That(okUtf8).IsTrue();
      await Assert.That(dynamicChar.WrittenSpan.ToString()).IsEqualTo("Hallo, Ada!");
      await Assert.That(Encoding.UTF8.GetString(dynamicUtf8.WrittenSpan)).IsEqualTo("Hallo, Ada!");
      await Assert.That(catalog.GetString("en", "missing.key")).IsEqualTo("missing.key");
   }
}
