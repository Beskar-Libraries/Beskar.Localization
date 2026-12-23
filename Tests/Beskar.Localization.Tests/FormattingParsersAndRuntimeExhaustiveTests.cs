using System.Buffers;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Formatting;
using Beskar.Localization.Parsers;
using Beskar.Localization.Runtime;
using Beskar.Localization.Telemetry;
using Beskar.Localization.Tests.Fixtures;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Tests;

public sealed class FormattingParsersAndRuntimeExhaustiveTests
{
   [Test]
   [Arguments(TextEscapeMode.None, "a<>&\"'\r\n\\", "a<>&\"'\r\n\\")]
   [Arguments(TextEscapeMode.Html, "a<>&\"'\r\n", "a&lt;&gt;&amp;&quot;&#39;\r\n")]
   [Arguments(TextEscapeMode.HtmlAttribute, "a<>&\"'\r\n", "a&lt;&gt;&amp;&quot;&#39;&#13;&#10;")]
   [Arguments(TextEscapeMode.JsonString, "\"\\\b\f\n\r\t\u0000\u001F", "\\\"\\\\\\b\\f\\n\\r\\t\\u0000\\u001F")]
   [Arguments(TextEscapeMode.UrlComponent, "AZaz09-._~ /?#&=%", "AZaz09-._~%20%2F%3F%23%26%3D%25")]
   public async Task EscapesAllModesIdenticallyAcrossCharAndUtf8Writers(TextEscapeMode mode, string input, string expected)
   {
      var charBuf = new ArrayBufferWriter<char>(128);
      var utf8Buf = new ArrayBufferWriter<byte>(128);
      var utf8BytesBuf = new ArrayBufferWriter<byte>(128);

      LocalizationBufferWriter.WriteText(charBuf, input.AsSpan(), mode);
      LocalizationBufferWriter.WriteTextUtf8(utf8Buf, input.AsSpan(), mode);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8BytesBuf, Encoding.UTF8.GetBytes(input), mode);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo(expected);
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo(expected);
      await Assert.That(Encoding.UTF8.GetString(utf8BytesBuf.WrittenSpan)).IsEqualTo(expected);
   }

   [Test]
   public async Task HandlesEmptyAndLargeUrlAndFormattableWritesInBufferWriter()
   {
      var charBuf = new ArrayBufferWriter<char>(16);
      var utf8Buf = new ArrayBufferWriter<byte>(16);

      LocalizationBufferWriter.WriteLiteral(charBuf, ReadOnlySpan<char>.Empty);
      LocalizationBufferWriter.WriteLiteralUtf8(utf8Buf, ReadOnlySpan<byte>.Empty);
      LocalizationBufferWriter.WriteText(charBuf, ReadOnlySpan<char>.Empty, TextEscapeMode.Html);
      LocalizationBufferWriter.WriteTextUtf8(utf8Buf, ReadOnlySpan<char>.Empty, TextEscapeMode.Html);

      await Assert.That(charBuf.WrittenCount).IsEqualTo(0);
      await Assert.That(utf8Buf.WrittenCount).IsEqualTo(0);

      var longUrl = new string('é', 200);
      LocalizationBufferWriter.WriteText(charBuf, longUrl.AsSpan(), TextEscapeMode.UrlComponent);
      LocalizationBufferWriter.WriteTextUtf8(utf8Buf, longUrl.AsSpan(), TextEscapeMode.UrlComponent);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo(Encoding.UTF8.GetString(utf8Buf.WrittenSpan));
      await Assert.That(charBuf.WrittenSpan.ToString()).StartsWith("%C3%A9");

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteBoolean(charBuf, false);
      LocalizationBufferWriter.WriteBooleanUtf8(utf8Buf, false);
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("false");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("false");

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteFormattable(charBuf, 1234.56m, "N2".AsSpan(), CultureInfo.GetCultureInfo("de-DE"), TextEscapeMode.Html);
      LocalizationBufferWriter.WriteFormattableUtf8(utf8Buf, 1234.56m, "N2".AsSpan(), CultureInfo.GetCultureInfo("de-DE"), TextEscapeMode.Html);
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("1.234,56");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("1.234,56");
   }

   [Test]
   [Arguments("number", "", "N")]
   [Arguments("number", "currency", "C")]
   [Arguments("number", "percent", "P0")]
   [Arguments("number", "integer", "N0")]
   [Arguments("number", "::F4", "F4")]
   [Arguments("number", "N3", "N3")]
   [Arguments("date", "", "d")]
   [Arguments("date", "short", "d")]
   [Arguments("date", "medium", "d")]
   [Arguments("date", "long", "D")]
   [Arguments("date", "full", "D")]
   [Arguments("date", "yyyy-MM-dd", "yyyy-MM-dd")]
   [Arguments("time", "", "t")]
   [Arguments("time", "short", "t")]
   [Arguments("time", "medium", "T")]
   [Arguments("time", "long", "T")]
   [Arguments("time", "full", "T")]
   [Arguments("time", "HH:mm:ss", "HH:mm:ss")]
   [Arguments("custom", "XYZ", "XYZ")]
   public async Task MapsAllIcuFormatSpecifiersAccurately(string icuType, string icuStyle, string expected)
   {
      var mapped = LocalizationBufferWriter.MapIcuFormatSpecifier(icuType.AsSpan(), icuStyle.AsSpan());

      await Assert.That(mapped.ToString()).IsEqualTo(expected);
   }

   [Test]
   [Arguments("qps-ploc", true, false)]
   [Arguments("qps-plocm", true, true)]
   [Arguments("en-XA", true, false)]
   [Arguments("ar-XB", true, true)]
   [Arguments("QPS-PLOCM", true, true)]
   [Arguments("en-US", false, false)]
   [Arguments("", false, false)]
   public async Task ClassifiesPseudoAndMirroredPseudoLocales(string locale, bool expectedPseudo, bool expectedMirrored)
   {
      await Assert.That(PseudoLocalizer.IsPseudoLocale(locale.AsSpan())).IsEqualTo(expectedPseudo);
      await Assert.That(PseudoLocalizer.IsMirroredPseudoLocale(locale.AsSpan())).IsEqualTo(expectedMirrored);
   }

   [Test]
   public async Task PseudoLocalizesCharAndUtf8IdenticallyWithPlaceholderAndHtmlPreservation()
   {
      var charBuf = new ArrayBufferWriter<char>(256);
      var utf8Buf = new ArrayBufferWriter<byte>(256);

      await Assert.That(() => PseudoLocalizer.WritePseudoLocalized(null!, "hi".AsSpan())).Throws<ArgumentNullException>();
      await Assert.That(() => PseudoLocalizer.WritePseudoLocalizedUtf8(null!, "hi".AsSpan())).Throws<ArgumentNullException>();

      PseudoLocalizer.WritePseudoLocalized(charBuf, "Hello <a href=\"x\">{outer {inner}}</a>!".AsSpan(), rightToLeft: false, preservePlaceholders: true);
      PseudoLocalizer.WritePseudoLocalizedUtf8(utf8Buf, "Hello <a href=\"x\">{outer {inner}}</a>!".AsSpan(), rightToLeft: false, preservePlaceholders: true);

      var charText = charBuf.WrittenSpan.ToString();
      var utf8Text = Encoding.UTF8.GetString(utf8Buf.WrittenSpan);

      await Assert.That(charText).IsEqualTo(utf8Text);
      await Assert.That(charText).Contains("<a href=\"x\">{outer {inner}}</a>");
      await Assert.That(charText).StartsWith("[!! ");
      await Assert.That(charText).EndsWith("!]");

      var unpreserved = PseudoLocalizer.PseudoLocalize("Hi {name}", rightToLeft: false, preservePlaceholders: false);
      await Assert.That(unpreserved).DoesNotContain("{name}");

      var emptyPseudo = PseudoLocalizer.PseudoLocalize("", rightToLeft: false);
      await Assert.That(emptyPseudo).IsEqualTo("[!!  !]");

      var rtl = PseudoLocalizer.PseudoLocalize("World", rightToLeft: true);
      await Assert.That(rtl).StartsWith("\u200F\u202E[");
      await Assert.That(rtl).EndsWith("]\u202C\u200F");
   }

   [Test]
   [Arguments("{v:string}", "Hello")]
   [Arguments("{v:int:D4}", "0042")]
   [Arguments("{v:int32}", "42")]
   [Arguments("{v:long:N0}", "9,000,000,000")]
   [Arguments("{v:int64}", "9000000000")]
   [Arguments("{v:double:F2}", "3.50")]
   [Arguments("{v:decimal:N2}", "19.95")]
   [Arguments("{v:datetime:yyyy-MM-dd}", "2026-12-23")]
   [Arguments("{v:datetimeoffset:yyyy-MM-dd}", "2026-12-23")]
   [Arguments("{v:dateonly:yyyy-MM-dd}", "2026-12-23")]
   [Arguments("{v:timeonly:HH:mm}", "14:30")]
   [Arguments("{v:guid:D}", "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")]
   [Arguments("{v:bool}", "true")]
   [Arguments("{v:boolean}", "true")]
   public async Task FormatsAllRuntimeSimplePlaceholderTypeKeywords(string template, string expected)
   {
      LocalizationArgument arg = template switch
      {
         var t when t.Contains("string") => LocalizationArgument.String("v", "Hello"),
         var t when t.Contains("int32") || t.Contains(":int:") => LocalizationArgument.Int32("v", 42),
         var t when t.Contains("long") || t.Contains("int64") => LocalizationArgument.Int64("v", 9_000_000_000L),
         var t when t.Contains("double") => LocalizationArgument.Double("v", 3.5),
         var t when t.Contains("decimal") => LocalizationArgument.Decimal("v", 19.95m),
         var t when t.Contains("datetimeoffset") => LocalizationArgument.DateTimeOffset("v", new DateTimeOffset(2026, 12, 23, 14, 30, 0, TimeSpan.Zero)),
         var t when t.Contains("datetime") => LocalizationArgument.DateTime("v", new DateTime(2026, 12, 23, 14, 30, 0, DateTimeKind.Utc)),
         var t when t.Contains("dateonly") => LocalizationArgument.DateOnly("v", new DateOnly(2026, 12, 23)),
         var t when t.Contains("timeonly") => LocalizationArgument.TimeOnly("v", new TimeOnly(14, 30, 0)),
         var t when t.Contains("guid") => LocalizationArgument.Guid("v", Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", CultureInfo.InvariantCulture)),
         _ => LocalizationArgument.Boolean("v", true)
      };

      var charOut = RuntimeMessageFormatter.FormatToString(template, "en", [arg]);
      var utf8Buf = new ArrayBufferWriter<byte>(64);
      RuntimeMessageFormatter.FormatUtf8(template.AsSpan(), "en".AsSpan(), [arg], utf8Buf);

      await Assert.That(charOut).IsEqualTo(expected);
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo(expected);
   }

   [Test]
   public async Task HandlesRuntimeEscapesSelectBooleanOrdinalsOffsetsAndMissingBranches()
   {
      await Assert.That(() => RuntimeMessageFormatter.Format("hi".AsSpan(), "en".AsSpan(), [], null!)).Throws<ArgumentNullException>();
      await Assert.That(() => RuntimeMessageFormatter.FormatUtf8("hi".AsSpan(), "en".AsSpan(), [], null!)).Throws<ArgumentNullException>();

      await Assert.That(RuntimeMessageFormatter.FormatToString("", "en", [])).IsEqualTo(string.Empty);
      await Assert.That(RuntimeMessageFormatter.FormatToString("Don't touch # or } or {}", "en", [])).IsEqualTo("Don't touch # or } or {}");
      await Assert.That(RuntimeMessageFormatter.FormatToString("'{x}' '#' '}' ''", "en", [])).IsEqualTo("{x} # } '");
      await Assert.That(RuntimeMessageFormatter.FormatToString("{{a}} }}", "en", [])).IsEqualTo("{a} }");

      var ordinalCase = RuntimeMessageFormatter.FormatToString(
         "{name} vs {Name}",
         "en",
         [LocalizationArgument.String("name", "lower"), LocalizationArgument.String("Name", "upper")]);
      await Assert.That(ordinalCase).IsEqualTo("lower vs upper");

      var boolSelect = RuntimeMessageFormatter.FormatToString(
         "{flag, select, true{Active} false{Inactive} other{Unknown}}",
         "en",
         [LocalizationArgument.Boolean("flag", true)]);
      await Assert.That(boolSelect).IsEqualTo("Active");

      var nonStringSelect = RuntimeMessageFormatter.FormatToString(
         "{flag, select, true{Active} other{Fallback}}",
         "en",
         [LocalizationArgument.Int32("flag", 1)]);
      await Assert.That(nonStringSelect).IsEqualTo("Fallback");

      var missingBranchPlural = RuntimeMessageFormatter.FormatToString(
         "{n, plural, one{# item}}",
         "en",
         [LocalizationArgument.Int32("n", 5)]);
      await Assert.That(missingBranchPlural).IsEqualTo(string.Empty);

      var negativeExact = RuntimeMessageFormatter.FormatToString(
         "{n, plural, =-1{Minus one} other{# items}}",
         "en",
         [LocalizationArgument.Int32("n", -1)]);
      await Assert.That(negativeExact).IsEqualTo("Minus one");

      var ordinal = RuntimeMessageFormatter.FormatToString(
         "{n, selectordinal, one{#st} two{#nd} few{#rd} other{#th}}",
         "en",
         [LocalizationArgument.Int32("n", 22)]);
      await Assert.That(ordinal).IsEqualTo("22nd");

      var icuNumber = RuntimeMessageFormatter.FormatToString(
         "{amt, number, ::F2} {missing, number, integer}",
         "de-DE",
         [LocalizationArgument.Decimal("amt", 12.5m)]);
      await Assert.That(icuNumber).IsEqualTo("12,50 {missing}");
   }

   [Test]
   [Arguments("[]")]
   [Arguments("\"root\"")]
   [Arguments("123")]
   [Arguments("{\"a\":123}")]
   [Arguments("{\"a\":true}")]
   [Arguments("{\"a\":null}")]
   [Arguments("{\"a\":[1,2]}")]
   public async Task RejectsInvalidJsonCatalogShapesInJsonCatalogParser(string invalidJson)
   {
      await Assert.That(() => JsonCatalogParser.Parse(invalidJson)).Throws<FormatException>();
   }

   [Test]
   public async Task ParsesComplexJsonAndPoCatalogEdgeCasesAtRuntime()
   {
      await Assert.That(() => JsonCatalogParser.Parse((string)null!)).Throws<ArgumentNullException>();

      var deepSb = new StringBuilder();

      for (var i = 0; i < 35; i++)
      {
         deepSb.Append("{\"a\":");
      }

      deepSb.Append("\"leaf\"");

      for (var i = 0; i < 35; i++)
      {
         deepSb.Append('}');
      }

      await Assert.That(() => JsonCatalogParser.Parse(deepSb.ToString())).Throws<Exception>();

      var richJson = "{\n"
         + "  \"dup\": \"first\",\n"
         + "  \"dup\": \"second\",\n"
         + "  \"nested\": { \"value\": \"raw\", \"extra\": \"sibling\" },\n"
         + "  \"structured\": { \"value\": \"Val\", \"description\": \"Desc\", \"context\": \"Ctx\", \"params\": { \"x\": \"int\" }, \"plural\": { \"one\": \"1\", \"bogus\": \"ignored\", \"other\": \"N\" } },\n"
         + "  \"trailing\": \"ok\",\n"
         + "}\n";

      var parsedJson = JsonCatalogParser.Parse(richJson);

      await Assert.That(parsedJson["dup"].Template).IsEqualTo("second");
      await Assert.That(parsedJson["nested.value"].Template).IsEqualTo("raw");
      await Assert.That(parsedJson["nested.extra"].Template).IsEqualTo("sibling");
      await Assert.That(parsedJson["structured"].Template).IsEqualTo("Val");
      await Assert.That(parsedJson["structured"].Description).IsEqualTo("Desc");
      await Assert.That(parsedJson["structured"].PluralTemplates!.Count).IsEqualTo(2);
      await Assert.That(parsedJson["trailing"].Template).IsEqualTo("ok");

      var poText = "msgid \"\"\r\n"
         + "msgstr \"\"\r\n"
         + "\"Language: ar\\n\"\r\n"
         + "\r\n"
         + "#. Line 1\r\n"
         + "#. Line 2\r\n"
         + "#: source.cs:10\r\n"
         + "#~ obsolete\r\n"
         + "msgctxt \"ui\"\r\n"
         + "msgid \"multi\"\r\n"
         + "\"_line\"\r\n"
         + "msgstr \"A\\nB\\t\\\"C\\\"\\\\\\q\"\r\n"
         + "\r\n"
         + "msgid \"dup\"\r\n"
         + "msgstr \"one\"\r\n"
         + "\r\n"
         + "msgid \"dup\"\r\n"
         + "msgstr \"two\"\r\n"
         + "\r\n"
         + "msgid \"auto_other\"\r\n"
         + "msgid_plural \"auto_others\"\r\n"
         + "msgstr[0] \"zero\"\r\n"
         + "msgstr[1] \"one\"\r\n";

      var parsedPo = PoCatalogParser.Parse(poText.AsSpan(), ReadOnlySpan<char>.Empty, out var headerLang);

      await Assert.That(headerLang).IsEqualTo("ar");
      await Assert.That(parsedPo["ui.multi_line"].Description).IsEqualTo("Line 1 Line 2");
      await Assert.That(parsedPo["ui.multi_line"].Template).IsEqualTo("A\nB\t\"C\"\\q");
      await Assert.That(parsedPo["dup"].Template).IsEqualTo("two");
      await Assert.That(parsedPo["auto_other"].Template).Contains("other{");

      await Assert.That(() => PoCatalogParser.Parse("msgid unquoted\nmsgstr \"x\"\n".AsSpan(), "en".AsSpan(), out _)).Throws<FormatException>();
   }

   [Test]
   public async Task ExercisesRuntimeLocalizationCatalogGuardsFallbacksAndCoverage()
   {
      await Assert.That(() => new RuntimeLocalizationCatalog("", LocaleTag.English, new Dictionary<LocaleTag, IReadOnlyDictionary<string, CatalogEntryRecord>>())).Throws<ArgumentException>();
      await Assert.That(() => new RuntimeLocalizationCatalog("Cat", LocaleTag.English, null!)).Throws<ArgumentNullException>();
      await Assert.That(() => RuntimeLocalizationCatalog.FromStrings("Cat", "en", null!)).Throws<ArgumentNullException>();
      await Assert.That(() => RuntimeLocalizationCatalog.FromStrings("Cat", "not_valid_123456789", new Dictionary<string, IReadOnlyDictionary<string, string>>())).Throws<FormatException>();

      var catalog = RuntimeLocalizationCatalog.FromStrings(
         "RuntimeCat",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string>
            {
               ["plain"] = "Plain value",
               ["greet"] = "Hello {name}"
            },
            ["de"] = new Dictionary<string, string>
            {
               ["greet"] = "Hallo {name}"
            }
         },
         aliases: new Dictionary<string, string> { ["gsw"] = "de" },
         customFallbacks: new Dictionary<string, string> { ["de-CH"] = "de" });

      await Assert.That(() => catalog.TryFormat("en", "plain", null!)).Throws<ArgumentNullException>();
      await Assert.That(() => catalog.TryFormatUtf8("en", "plain", null!)).Throws<ArgumentNullException>();
      await Assert.That(catalog.ContainsLocale("DE")).IsTrue();
      await Assert.That(catalog.ContainsLocale(new string('a', 70))).IsFalse();
      await Assert.That(catalog.ResolveLocale("gsw").Canonical).IsEqualTo("de");
      await Assert.That(catalog.ResolveLocale("fr-FR").Canonical).IsEqualTo("en");
      await Assert.That(catalog.NegotiateAcceptLanguage("de-CH;q=0.9, en;q=0.5".AsSpan()).Canonical).IsEqualTo("de");
      await Assert.That(catalog.NegotiateAcceptLanguage("de-CH;q=0.9, en;q=0.5"u8).Canonical).IsEqualTo("de");
      await Assert.That(catalog.GetString("de", "plain")).IsEqualTo("Plain value");
      await Assert.That(catalog.GetString("de", "unknown.key")).IsEqualTo("unknown.key");

      var charBuf = new ArrayBufferWriter<char>(64);
      var utf8Buf = new ArrayBufferWriter<byte>(64);

      await Assert.That(catalog.TryFormat("de", "greet", [LocalizationArgument.String("name", "Ada")], charBuf)).IsTrue();
      await Assert.That(catalog.TryFormatUtf8("de", "greet", [LocalizationArgument.String("name", "Ada")], utf8Buf)).IsTrue();
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("Hallo Ada");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("Hallo Ada");
      await Assert.That(catalog.TryFormat("de", "missing", charBuf)).IsFalse();
   }

   [Test]
   public async Task ExercisesDefaultLocalizationFormatterMessageSourceAndAllMissingKeyBehaviors()
   {
      var registry = new CompositeLocalizationCatalogRegistry([TestCatalog.Instance]);
      var metrics = new LocalizationMetrics();
      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("en", "override.only", "Overridden {x}");

      var formatter = new DefaultLocalizationFormatter(
         registry,
         new LocalizationFormattingOptions { EnablePseudoLocalization = true, MissingKeyBehavior = MissingKeyBehavior.ReturnKey },
         overrides,
         metrics);

      ILocalizedMessageSource messageSource = formatter;

      await Assert.That(() => new DefaultLocalizationFormatter(null!)).Throws<ArgumentNullException>();
      await Assert.That(() => formatter.TryWrite("en", "k", [], null!)).Throws<ArgumentNullException>();
      await Assert.That(() => formatter.TryWriteUtf8("en", "k", [], null!)).Throws<ArgumentNullException>();
      await Assert.That(() => messageSource.TryWriteMessage("en", LocalizedMessage.FromKey("k"), null!)).Throws<ArgumentNullException>();
      await Assert.That(() => messageSource.TryWriteMessageUtf8("en", LocalizedMessage.FromKey("k"), null!)).Throws<ArgumentNullException>();

      var charBuf = new ArrayBufferWriter<char>(128);
      var utf8Buf = new ArrayBufferWriter<byte>(128);

      var defaultTextMsg = LocalizedMessage.FromKey("no.such.key", "Default fallback");
      await Assert.That(messageSource.TryWriteMessage("en", defaultTextMsg, charBuf)).IsTrue();
      await Assert.That(messageSource.TryWriteMessageUtf8("en", defaultTextMsg, utf8Buf)).IsTrue();
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("Default fallback");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("Default fallback");

      var missingNoDefault = LocalizedMessage.FromKey("no.such.key");
      await Assert.That(messageSource.TryWriteMessage("en", missingNoDefault, charBuf)).IsFalse();
      await Assert.That(messageSource.TryWriteMessageUtf8("en", missingNoDefault, utf8Buf)).IsFalse();
      await Assert.That(messageSource.ResolveMessage("en", missingNoDefault)).IsEqualTo("no.such.key");

      var pseudoOverride = formatter.Format("qps-ploc", "override.only", [LocalizationArgument.String("x", "1")]);
      var pseudoMirrored = formatter.Format("qps-plocm", TestCatalog.Keys.StaticNotice);
      var emptyLocale = formatter.Format(ReadOnlySpan<char>.Empty, TestCatalog.Keys.StaticNotice);

      await Assert.That(pseudoOverride).StartsWith("[!! ");
      await Assert.That(pseudoMirrored).StartsWith("\u200F\u202E[");
      await Assert.That(emptyLocale).IsEqualTo("System operational.");

      var utf8Escaped = new ArrayBufferWriter<byte>(128);
      await Assert.That(formatter.TryWriteUtf8("de", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "<b>Ada</b>")], utf8Escaped, TextEscapeMode.Html)).IsTrue();
      await Assert.That(Encoding.UTF8.GetString(utf8Escaped.WrittenSpan)).IsEqualTo("Hallo, &lt;b&gt;Ada&lt;/b&gt;!");

      var strictUtf8 = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions { FallbackStrategy = LocaleFallbackStrategy.Strict });
      await Assert.That(strictUtf8.TryWriteUtf8("de-AT", TestCatalog.Keys.StaticNotice, [], utf8Escaped)).IsFalse();
      await Assert.That(strictUtf8.TryWriteUtf8("de", TestCatalog.Keys.StaticNotice, [], utf8Escaped)).IsTrue();
   }

   [Test]
   public async Task ExercisesRegistryOverridesAmbientContextCultureCachePoolMetricsAndDi()
   {
      await Assert.That(() => new CompositeLocalizationCatalogRegistry(null!)).Throws<ArgumentNullException>();

      var emptyRegistry = new CompositeLocalizationCatalogRegistry([]);
      await Assert.That(emptyRegistry.DefaultLocale).IsEqualTo(LocaleTag.English);
      await Assert.That(emptyRegistry.Catalogs.Count).IsEqualTo(0);
      await Assert.That(emptyRegistry.TryGetCatalog("missing", out _)).IsFalse();
      await Assert.That(emptyRegistry.TryFindCatalogForKey("missing", out _)).IsFalse();

      var dupCatalog = RuntimeLocalizationCatalog.FromStrings(
         "TestCatalog",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string> { ["only.in.dup"] = "Dup" }
         });

      var registry = new CompositeLocalizationCatalogRegistry([null!, TestCatalog.Instance, TestCatalog.Instance, dupCatalog]);
      await Assert.That(registry.Catalogs.Count).IsEqualTo(2);
      await Assert.That(registry.TryGetCatalog("testcatalog", out var foundCat)).IsTrue();
      await Assert.That(ReferenceEquals(foundCat, TestCatalog.Instance)).IsTrue();
      await Assert.That(registry.NegotiateAcceptLanguage("de-AT;q=0.9, en;q=0.5".AsSpan()).Canonical).IsEqualTo("de");
      await Assert.That(registry.NegotiateAcceptLanguage("de-AT;q=0.9, en;q=0.5"u8).Canonical).IsEqualTo("de");

      var overrides = new InMemoryLocalizationOverrideProvider();
      await Assert.That(() => overrides.TrySetOverride("", "k", "v")).Throws<ArgumentException>();
      await Assert.That(() => overrides.TrySetOverride("en", "", "v")).Throws<ArgumentException>();
      await Assert.That(() => overrides.TrySetOverride("en", "k", null!)).Throws<ArgumentNullException>();
      await Assert.That(overrides.RemoveOverride("", "k")).IsFalse();
      await Assert.That(overrides.RemoveOverride("en", "")).IsFalse();
      await Assert.That(overrides.TryGetOverride("en", "", "", out _)).IsFalse();
      await Assert.That(overrides.TryGetOverride("en", "k", "", out _)).IsFalse();

      overrides.TrySetOverride("de", "k", "TenantParent", scopeId: "acme");
      overrides.TrySetOverride("de-AT", "k", "GlobalSpecific");
      var scopeBeatsGlobalSpecific = overrides.TryGetOverride("de-AT", "k", "acme", out var scopedVal);
      await Assert.That(scopeBeatsGlobalSpecific).IsTrue();
      await Assert.That(scopedVal).IsEqualTo("TenantParent");

      var accessor = new AmbientLocalizationContextAccessor();
      await Assert.That(() => accessor.Push(null!)).Throws<ArgumentNullException>();

      var ctxFromEmpty = new LocalizationContext(LocaleTag.Empty, "   ");
      var ctxFromInvalid = LocalizationContext.FromTag("not_valid_123456789".AsSpan());
      await Assert.That(ctxFromEmpty.Locale).IsEqualTo(LocaleTag.English);
      await Assert.That(ctxFromEmpty.ScopeId).IsNull();
      await Assert.That(ctxFromInvalid.Locale).IsEqualTo(LocaleTag.English);

      var outerGuard = accessor.Push(LocalizationContext.FromTag("de".AsSpan(), "s1"));
      outerGuard.Dispose();
      outerGuard.Dispose();
      await Assert.That(accessor.Current).IsNull();

      var task1 = Task.Run(async () =>
      {
         using (accessor.Push(LocalizationContext.FromTag("de".AsSpan())))
         {
            await Task.Yield();
            return accessor.Current?.Locale.Canonical;
         }
      });

      var task2 = Task.Run(async () =>
      {
         using (accessor.Push(LocalizationContext.FromTag("ar".AsSpan())))
         {
            await Task.Yield();
            return accessor.Current?.Locale.Canonical;
         }
      });

      var results = await Task.WhenAll(task1, task2);
      await Assert.That(results[0]).IsEqualTo("de");
      await Assert.That(results[1]).IsEqualTo("ar");
      await Assert.That(accessor.Current).IsNull();

      await Assert.That(LocalizationCultureCache.Get(ReadOnlySpan<char>.Empty)).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get(new string('a', 70).AsSpan())).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get("qps-ploc".AsSpan())).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get("qps-plocm".AsSpan())).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get("en-xa".AsSpan())).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get("ar-xb".AsSpan())).IsEqualTo(CultureInfo.InvariantCulture);
      await Assert.That(LocalizationCultureCache.Get("de".AsSpan()).IsReadOnly).IsTrue();

      var rented = CharBufferWriterPool.Rent();
      rented.GetSpan(5000);
      rented.Advance(5000);
      CharBufferWriterPool.Return(rented);
      await Assert.That(() => CharBufferWriterPool.Return(null!)).Throws<ArgumentNullException>();

      var observed = new Dictionary<string, long>(StringComparer.Ordinal);
      using var listener = new MeterListener();
      listener.InstrumentPublished = (inst, l) =>
      {
         if (inst.Meter.Name == LocalizationMetrics.MeterName)
         {
            l.EnableMeasurementEvents(inst);
         }
      };
      listener.SetMeasurementEventCallback<long>((inst, val, _, _) =>
      {
         observed[inst.Name] = observed.GetValueOrDefault(inst.Name) + val;
      });
      listener.Start();

      using (var metrics = new LocalizationMetrics())
      {
         metrics.RecordLookupHit();
         metrics.RecordOverrideHit();
         metrics.RecordMissingKey();
         metrics.RecordNegotiation();

         await Assert.That(metrics.LookupHitCount).IsEqualTo(1);
         await Assert.That(metrics.OverrideHitCount).IsEqualTo(1);
         await Assert.That(metrics.MissingKeyCount).IsEqualTo(1);
         await Assert.That(metrics.NegotiationCount).IsEqualTo(1);
      }

      await Assert.That(observed["beskar.localization.lookups.hit"]).IsGreaterThanOrEqualTo(1);
      await Assert.That(observed["beskar.localization.overrides.hit"]).IsGreaterThanOrEqualTo(1);
      await Assert.That(observed["beskar.localization.lookups.missing"]).IsGreaterThanOrEqualTo(1);
      await Assert.That(observed["beskar.localization.negotiations"]).IsGreaterThanOrEqualTo(1);

      await Assert.That(() => ((IServiceCollection)null!).AddBeskarLocalization()).Throws<ArgumentNullException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).AddCatalog(TestCatalog.Instance)).Throws<ArgumentNullException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).UseOverrideProvider(overrides)).Throws<ArgumentNullException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).UseInMemoryOverrides()).Throws<ArgumentNullException>();

      var services = new ServiceCollection();
      var builder = services.AddBeskarLocalization();
      await Assert.That(() => builder.AddCatalog((ILocalizationCatalog)null!)).Throws<ArgumentNullException>();
      await Assert.That(() => builder.UseOverrideProvider(null!)).Throws<ArgumentNullException>();

      builder
         .AddCatalog<TestCatalog>()
         .AddCatalog(PoCatalog.Instance)
         .UseOverrideProvider(overrides);

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var fmt = sp.GetRequiredService<ILocalizationFormatter>();
      var src = sp.GetRequiredService<ILocalizedMessageSource>();
      var reg = sp.GetRequiredService<ILocalizationCatalogRegistry>();

      await Assert.That(ReferenceEquals(fmt, src)).IsTrue();
      await Assert.That(reg.Catalogs.Count).IsEqualTo(2);
   }
}
