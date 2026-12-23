using System.Buffers;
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

public sealed class FormattingAndParsersTests
{
   [Test]
   public async Task EscapesHtmlJsonAndUrlInBothCharAndUtf8Writers()
   {
      var charBuf = new ArrayBufferWriter<char>(128);
      var utf8Buf = new ArrayBufferWriter<byte>(128);

      LocalizationBufferWriter.WriteText(charBuf, "<script>\"&'</script>", TextEscapeMode.Html);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, "<script>\"&'</script>"u8, TextEscapeMode.Html);

      var expectedHtml = "&lt;script&gt;&quot;&amp;&#39;&lt;/script&gt;";
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo(expectedHtml);
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo(expectedHtml);

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteText(charBuf, "line1\n\"quoted\"\\", TextEscapeMode.JsonString);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, "line1\n\"quoted\"\\"u8, TextEscapeMode.JsonString);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("line1\\n\\\"quoted\\\"\\\\");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("line1\\n\\\"quoted\\\"\\\\");

      charBuf.ResetWrittenCount();
      utf8Buf.ResetWrittenCount();
      LocalizationBufferWriter.WriteText(charBuf, "a b/c?", TextEscapeMode.UrlComponent);
      LocalizationBufferWriter.WriteUtf8Bytes(utf8Buf, "a b/c?"u8, TextEscapeMode.UrlComponent);

      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("a%20b%2Fc%3F");
      await Assert.That(Encoding.UTF8.GetString(utf8Buf.WrittenSpan)).IsEqualTo("a%20b%2Fc%3F");
   }

   [Test]
   public async Task FormatsRuntimeIcuPluralOffsetSelectAndDecimalHash()
   {
      var template = "{gender, select, female{{count, plural, offset:1 =0{Zero} =1{{user}} one{{user} + # other (f)} other{{user} + # others (f)}}} other{{count, plural, one{# unit} other{# units}}}}";

      var r1 = RuntimeMessageFormatter.FormatToString(template, "en", [
         LocalizationArgument.String("gender", "female"),
         LocalizationArgument.Int32("count", 2),
         LocalizationArgument.String("user", "Ada")
      ]);

      var r2 = RuntimeMessageFormatter.FormatToString(template, "en", [
         LocalizationArgument.String("gender", "other"),
         LocalizationArgument.Decimal("count", 1.5m)
      ]);

      var escaped = RuntimeMessageFormatter.FormatToString("Use ''{literal}'' and {{braces}} for {name}", "en", [
         LocalizationArgument.String("name", "Bob")
      ]);

      await Assert.That(r1).IsEqualTo("Ada + 1 other (f)");
      await Assert.That(r2).IsEqualTo("1.5 units");
      await Assert.That(escaped).IsEqualTo("Use '{literal}' and {braces} for Bob");
   }

   [Test]
   public async Task SupportsLocalDateTimeDateOnlyAndTimeOnlyArgumentsWithoutThrowing()
   {
      var localDt = new DateTime(2026, 12, 23, 15, 30, 0, DateTimeKind.Local);
      var dateOnly = new DateOnly(2026, 12, 23);
      var timeOnly = new TimeOnly(15, 30, 45);

      var dtArg = LocalizationArgument.DateTime("dt", localDt);
      var dArg = LocalizationArgument.DateOnly("d", dateOnly);
      var tArg = LocalizationArgument.TimeOnly("t", timeOnly);

      var formatted = RuntimeMessageFormatter.FormatToString(
         "{dt:yyyy-MM-dd HH:mm} | {d:yyyy-MM-dd} | {t:HH:mm:ss}",
         "en",
         [dtArg, dArg, tArg]);

      await Assert.That(dArg.DateOnlyValue).IsEqualTo(dateOnly);
      await Assert.That(tArg.TimeOnlyValue).IsEqualTo(timeOnly);
      await Assert.That(formatted).IsEqualTo("2026-12-23 15:30 | 2026-12-23 | 15:30:45");
   }

   [Test]
   public async Task EnforcesMaxOutputLengthBudgetAndOptionsValidation()
   {
      var options = new LocalizationFormattingOptions();
      await Assert.That(() => options.MaxOutputLength = 32).Throws<ArgumentOutOfRangeException>();

      options.MaxOutputLength = 64;
      var payload = new string('x', 200);
      var truncated = RuntimeMessageFormatter.FormatToString(
         "Prefix-{val}",
         "en",
         [LocalizationArgument.String("val", payload)],
         maxOutputLength: options.MaxOutputLength);

      await Assert.That(truncated.Length).IsLessThanOrEqualTo(64);
      await Assert.That(truncated).StartsWith("Prefix-");
   }

   [Test]
   public async Task EnforcesFallbackStrategiesInDefaultLocalizationFormatter()
   {
      var registry = new CompositeLocalizationCatalogRegistry([TestCatalog.Instance]);

      var strict = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions
      {
         FallbackStrategy = LocaleFallbackStrategy.Strict
      });

      var parentOnly = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions
      {
         FallbackStrategy = LocaleFallbackStrategy.ParentOnly
      });

      var exactOrDefault = new DefaultLocalizationFormatter(registry, new LocalizationFormattingOptions
      {
         FallbackStrategy = LocaleFallbackStrategy.ExactOrDefault
      });

      var writer = new ArrayBufferWriter<char>(64);

      await Assert.That(strict.TryWrite("de-AT", TestCatalog.Keys.StaticNotice, [], writer)).IsFalse();
      await Assert.That(strict.TryWrite("de", TestCatalog.Keys.StaticNotice, [], writer)).IsTrue();

      writer.ResetWrittenCount();
      await Assert.That(parentOnly.TryWrite("fr-FR", TestCatalog.Keys.StaticNotice, [], writer)).IsFalse();
      await Assert.That(parentOnly.TryWrite("de-AT", TestCatalog.Keys.StaticNotice, [], writer)).IsTrue();
      await Assert.That(writer.WrittenSpan.ToString()).IsEqualTo("System betriebsbereit.");

      writer.ResetWrittenCount();
      await Assert.That(exactOrDefault.TryWrite("de-AT", TestCatalog.Keys.StaticNotice, [], writer)).IsTrue();
      await Assert.That(writer.WrittenSpan.ToString()).IsEqualTo("System operational.");
   }

   [Test]
   public async Task PseudoLocalizesPreservingPlaceholdersAndHtmlTags()
   {
      var accented = PseudoLocalizer.PseudoLocalize("Hello <b>{name}</b>!", rightToLeft: false, preservePlaceholders: true);
      var rtl = PseudoLocalizer.PseudoLocalize("Hello {name}", rightToLeft: true, preservePlaceholders: true);

      await Assert.That(accented).Contains("<b>{name}</b>");
      await Assert.That(accented).StartsWith("[!! ");
      await Assert.That(rtl).StartsWith("\u200F\u202E[");
      await Assert.That(rtl).Contains("{name}");
   }

   [Test]
   public async Task ParsesRuntimeJsonAndPoCatalogsAndFastPathsPlainUtf8Literals()
   {
      var json = """
      {
        "auth": {
          "login": { "value": "Sign in", "description": "Login CTA" },
          "attempts": { "plural": { "one": "# attempt", "other": "# attempts" } }
        }
      }
      """;

      var po = """
      msgid ""
      msgstr ""
      "Language: pl\n"

      #. Save button
      #, fuzzy
      msgctxt "btn"
      msgid "save"
      msgstr "Zapisz"

      msgctxt "btn"
      msgid "items"
      msgid_plural "items_plural"
      msgstr[0] "# element"
      msgstr[1] "# elementy"
      msgstr[2] "# elementów"
      msgstr[3] "# elementu"
      """;

      var jsonEntries = JsonCatalogParser.Parse(json);
      var poEntries = PoCatalogParser.Parse(po.AsSpan(), "pl", out var headerLang);

      await Assert.That(jsonEntries["auth.login"].Template).IsEqualTo("Sign in");
      await Assert.That(jsonEntries["auth.login"].Description).IsEqualTo("Login CTA");
      await Assert.That(jsonEntries["auth.attempts"].PluralTemplates).IsNotNull();

      await Assert.That(headerLang).IsEqualTo("pl");
      await Assert.That(poEntries["btn.save"].Template).IsEqualTo("Zapisz");
      await Assert.That(poEntries["btn.save"].IsFuzzy).IsTrue();
      await Assert.That(poEntries["btn.items"].PluralTemplates![PluralCategory.Few]).IsEqualTo("# elementy");

      var runtimeCatalog = new RuntimeLocalizationCatalog(
         "RuntimeDemo",
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         new Dictionary<LocaleTag, IReadOnlyDictionary<string, CatalogEntryRecord>>
         {
            [LocaleTag.Parse("en", CultureInfo.InvariantCulture)] = jsonEntries
         });

      var utf8Writer = new ArrayBufferWriter<byte>(64);
      var ok = runtimeCatalog.TryFormatUtf8("en", "auth.login", utf8Writer);
      await Assert.That(ok).IsTrue();
      await Assert.That(Encoding.UTF8.GetString(utf8Writer.WrittenSpan)).IsEqualTo("Sign in");
   }

   [Test]
   public async Task EnforcesBoundedCapacityAndTenantFallbackOnOverrideProvider()
   {
      var provider = new InMemoryLocalizationOverrideProvider(maxEntries: 2);

      var a = provider.TrySetOverride("de", "welcome", "Global DE");
      var b = provider.TrySetOverride("de", "welcome", "Tenant DE", scopeId: "acme");
      var c = provider.TrySetOverride("fr", "other", "Overflow");

      await Assert.That(a).IsTrue();
      await Assert.That(b).IsTrue();
      await Assert.That(c).IsFalse();
      await Assert.That(provider.Count).IsEqualTo(2);

      var hitTenant = provider.TryGetOverride("de-AT", "welcome", "acme", out var tenantVal);
      var hitGlobal = provider.TryGetOverride("de-AT", "welcome", "other-tenant", out var globalVal);

      await Assert.That(hitTenant).IsTrue();
      await Assert.That(tenantVal).IsEqualTo("Tenant DE");
      await Assert.That(hitGlobal).IsTrue();
      await Assert.That(globalVal).IsEqualTo("Global DE");
   }

   [Test]
   public async Task RestoresNestedAmbientContextsDeterministically()
   {
      var accessor = new AmbientLocalizationContextAccessor();
      await Assert.That(accessor.Current).IsNull();

      using (accessor.Push(LocalizationContext.FromTag("de-DE", "t1")))
      {
         await Assert.That(accessor.Current!.Locale.Canonical).IsEqualTo("de-DE");
         await Assert.That(accessor.Current!.ScopeId).IsEqualTo("t1");

         using (accessor.Push(LocalizationContext.FromTag("ar-SA", "t2")))
         {
            await Assert.That(accessor.Current!.Locale.Canonical).IsEqualTo("ar-SA");
            await Assert.That(accessor.Current!.Direction).IsEqualTo(TextDirection.RightToLeft);
         }

         await Assert.That(accessor.Current!.Locale.Canonical).IsEqualTo("de-DE");
      }

      await Assert.That(accessor.Current).IsNull();
   }

   [Test]
   public async Task BuildsDiContainerWithScopeValidationAndRecordsMetrics()
   {
      var services = new ServiceCollection();
      services
         .AddBeskarLocalization(o =>
         {
            o.EnablePseudoLocalization = true;
            o.MissingKeyBehavior = MissingKeyBehavior.ReturnBracketedKey;
         })
         .AddCatalog(TestCatalog.Instance)
         .UseInMemoryOverrides(o => o.TrySetOverride("en", TestCatalog.Keys.StaticNotice, "Overridden notice."));

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var formatter = sp.GetRequiredService<ILocalizationFormatter>();
      var metrics = sp.GetRequiredService<LocalizationMetrics>();

      var overridden = formatter.Format("en", TestCatalog.Keys.StaticNotice);
      var compiled = formatter.Format("de", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "Lukas")]);
      var missing = formatter.Format("en", "does.not.exist");
      var pseudo = formatter.Format("qps-ploc", TestCatalog.Keys.Welcome, [LocalizationArgument.String("name", "Lukas")]);

      await Assert.That(overridden).IsEqualTo("Overridden notice.");
      await Assert.That(compiled).IsEqualTo("Hallo, Lukas!");
      await Assert.That(missing).IsEqualTo("[does.not.exist]");
      await Assert.That(pseudo).StartsWith("[!! ");
      await Assert.That(metrics.OverrideHitCount).IsEqualTo(1);
      await Assert.That(metrics.LookupHitCount).IsEqualTo(2);
      await Assert.That(metrics.MissingKeyCount).IsEqualTo(1);
   }
}
