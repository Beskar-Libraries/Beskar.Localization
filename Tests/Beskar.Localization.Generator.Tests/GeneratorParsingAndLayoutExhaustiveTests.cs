using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorParsingAndLayoutExhaustiveTests
{
   [Test]
   [Arguments("string", "global::System.ReadOnlySpan<char>")]
   [Arguments("text", "global::System.ReadOnlySpan<char>")]
   [Arguments("int", "int")]
   [Arguments("int32", "int")]
   [Arguments("long", "long")]
   [Arguments("int64", "long")]
   [Arguments("double", "double")]
   [Arguments("float", "double")]
   [Arguments("decimal", "decimal")]
   [Arguments("money", "decimal")]
   [Arguments("currency", "decimal")]
   [Arguments("datetime", "global::System.DateTime")]
   [Arguments("datetimeoffset", "global::System.DateTimeOffset")]
   [Arguments("dateonly", "global::System.DateOnly")]
   [Arguments("timeonly", "global::System.TimeOnly")]
   [Arguments("guid", "global::System.Guid")]
   [Arguments("bool", "bool")]
   [Arguments("boolean", "bool")]
   [Arguments("unknown_ignored", "global::System.ReadOnlySpan<char>")]
   public async Task EmitsExpectedCSharpParameterTypeForStructuredJsonParamsHint(string hintKeyword, string expectedCSharpType)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var json = "{\"m\":{\"value\":\"Val={v}\",\"params\":{\"v\":\"" + hintKeyword + "\"}}}";

      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", json));
      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      var generated = result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString();

      await Assert.That(errors).IsEmpty();
      await Assert.That(generated).Contains(expectedCSharpType + " v");
   }

   [Test]
   [Arguments("{v:C2}", "decimal")]
   [Arguments("{v:N2}", "double")]
   [Arguments("{v:F1}", "double")]
   [Arguments("{v:P0}", "double")]
   [Arguments("{v:E2}", "double")]
   [Arguments("{v:G}", "double")]
   [Arguments("{v:D4}", "int")]
   [Arguments("{v:X8}", "int")]
   [Arguments("{v:yyyy-MM-dd}", "global::System.DateTimeOffset")]
   [Arguments("{v:HH:mm}", "global::System.DateTimeOffset")]
   [Arguments("{v:O}", "global::System.DateTimeOffset")]
   [Arguments("{v:R}", "global::System.DateTimeOffset")]
   [Arguments("{v:s}", "global::System.DateTimeOffset")]
   [Arguments("{v, number}", "double")]
   [Arguments("{v, number, currency}", "decimal")]
   [Arguments("{v, number, percent}", "double")]
   [Arguments("{v, number, integer}", "long")]
   [Arguments("{v, number, ::F3}", "double")]
   [Arguments("{v, date, short}", "global::System.DateTimeOffset")]
   [Arguments("{v, date, long}", "global::System.DateTimeOffset")]
   [Arguments("{v, time, short}", "global::System.DateTimeOffset")]
   [Arguments("{v, time, full}", "global::System.DateTimeOffset")]
   public async Task InfersExpectedCSharpParameterTypeFromFormatAndIcuSpecifiers(string placeholder, string expectedCSharpType)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var json = "{\"m\":\"Val=" + placeholder + "\"}";

      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", json));
      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      var generated = result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString();

      await Assert.That(errors).IsEmpty();
      await Assert.That(generated).Contains(expectedCSharpType + " v");
   }

   [Test]
   public async Task ParsesStructuredPluralOnlyJsonEntriesAllJsonEscapesAndTrailingCommas()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace StructuredDemo;
      [LocalizationCatalog(BaseName = "StructCat", DefaultLocale = "en")]
      public partial class StructCatalog;
      public static class Probe
      {
         public static string Run()
         {
            var en = StructCatalog.For("en");
            return $"{en.Items(1)}|{en.Items(4)}|{en.Escapes()}";
         }
      }
      """;

      var json = "{\n"
         + "  \"items\": {\n"
         + "    \"plural\": {\n"
         + "      \"one\": \"# item\",\n"
         + "      \"other\": \"# items\",\n"
         + "    },\n"
         + "    \"description\": \"Item count\",\n"
         + "  },\n"
         + "  \"escapes\": \"\\b\\f\\n\\r\\t\\/\\\"\\\\\\u00E4\",\n"
         + "}\n";

      var compiled = GeneratorTestDriver.CompileAndEmit("StructuredDemoProject", source, [new InMemoryAdditionalText("StructCat.en.json", json)]);
      await Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var output = (string)asm.GetType("StructuredDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(output).IsEqualTo("1 item|4 items|\b\f\n\r\t/\"\\ä");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   [Arguments("ar", 6, "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"z\"\nmsgstr[1] \"o\"\nmsgstr[2] \"t\"\nmsgstr[3] \"f\"\nmsgstr[4] \"m\"\nmsgstr[5] \"x\"\n")]
   [Arguments("sl", 4, "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"o\"\nmsgstr[1] \"t\"\nmsgstr[2] \"f\"\nmsgstr[3] \"x\"\n")]
   [Arguments("hr", 3, "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"o\"\nmsgstr[1] \"f\"\nmsgstr[2] \"x\"\n")]
   [Arguments("ga", 5, "msgid \"items\"\nmsgid_plural \"items_p\"\nmsgstr[0] \"o\"\nmsgstr[1] \"t\"\nmsgstr[2] \"f\"\nmsgstr[3] \"m\"\nmsgstr[4] \"x\"\n")]
   public async Task CompilesGettextPoPluralFormsAcrossMultiCategoryLanguagesWithoutBloc012(string locale, int expectedForms, string poBody)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace PoDemo;\n[LocalizationCatalog(BaseName = \"PoCat\", DefaultLocale = \"" + locale + "\")]\npublic partial class PoCat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("PoCat." + locale + ".po", poBody));
      var errorsOrPluralWarns = result.RunResult.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error || d.Id == "BLOC012").ToArray();

      await Assert.That(expectedForms).IsGreaterThan(0);
      await Assert.That(errorsOrPluralWarns).IsEmpty();
      await Assert.That(result.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(1);
   }

   [Test]
   [Arguments("Billing/Messages", "Modules/Billing/Messages.en.json", "Modules/Billing/Messages.de.json")]
   [Arguments("Billing\\Messages", "Modules\\Billing\\Messages.en.json", "Modules\\Billing\\Messages.de.json")]
   [Arguments("Billing/Messages", "Modules\\Billing/en\\LC_MESSAGES\\Messages.po", "Modules\\Billing/de\\LC_MESSAGES\\Messages.po")]
   [Arguments("Billing/Messages", "Modules/Billing/Messages/en.json", "Modules/Billing/Messages/de.json")]
   [Arguments("Billing/Messages", "Modules/Billing/en/Messages.json", "Modules/Billing/de/Messages.json")]
   [Arguments("Billing/Messages", "Modules/Billing/en/LC_MESSAGES/Messages.po", "Modules/Billing/de/LC_MESSAGES/Messages.po")]
   [Arguments("RootCat", "/RootCat.en.json", "/RootCat.de.json")]
   [Arguments("My.Dotted.Base", "Locales/My.Dotted.Base.en.json", "Locales/My.Dotted.Base.de.json")]
   public async Task MatchesAllPathQualifiedAndDottedBaseNameLayouts(string baseName, string enPath, string dePath)
   {
      var escapedBase = baseName.Replace("\\", "\\\\");
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace PathDemo;\n[LocalizationCatalog(BaseName = \"" + escapedBase + "\", DefaultLocale = \"en\")]\npublic partial class PathCat;";

      var isPo = enPath.EndsWith(".po", StringComparison.OrdinalIgnoreCase);
      var enContent = isPo ? "msgid \"ok\"\nmsgstr \"OK\"\n" : "{\"ok\":\"OK\"}";
      var deContent = isPo ? "msgid \"ok\"\nmsgstr \"Gut\"\n" : "{\"ok\":\"Gut\"}";

      var result = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText(enPath, enContent),
         new InMemoryAdditionalText(dePath, deContent));

      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      var generated = result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString();

      await Assert.That(errors).IsEmpty();
      await Assert.That(generated).Contains("\"Gut\"");
   }

   [Test]
   public async Task SupportsExplicitFormatFilteringAndTwoCatalogsSharingSameBaseName()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Contracts.Enums;

      namespace SharedBaseDemo;

      [LocalizationCatalog(BaseName = "Shared", Format = CatalogSourceFormat.Json, DefaultLocale = "en")]
      public partial class JsonOnlyCatalog;

      [LocalizationCatalog(BaseName = "Shared", Format = CatalogSourceFormat.Po, DefaultLocale = "en")]
      public partial class PoOnlyCatalog;

      [LocalizationCatalog(BaseName = "Shared", Format = CatalogSourceFormat.Json, DefaultLocale = "en")]
      public partial class SecondJsonCatalog;
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("Shared.en.json", "{\"msg\":\"FromJson\"}"),
         new InMemoryAdditionalText("Shared.en.po", "msgid \"msg\"\nmsgstr \"FromPo\"\n")
      ];

      var result = GeneratorTestDriver.Run(source, files);
      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(result.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(3);

      var jsonSrc = result.RunResult.Results[0].GeneratedSources.Single(static s => s.HintName.Contains("JsonOnlyCatalog")).SourceText.ToString();
      var poSrc = result.RunResult.Results[0].GeneratedSources.Single(static s => s.HintName.Contains("PoOnlyCatalog")).SourceText.ToString();

      await Assert.That(jsonSrc).Contains("FromJson");
      await Assert.That(poSrc).Contains("FromPo");
   }

   [Test]
   public async Task ParsesPoBomCrlfMultilineContinuationsExtractedCommentsAndAutoOtherFallback()
   {
      var source = """
      using System.Linq;
      using Beskar.Localization.Contracts.Attributes;
      namespace PoRichDemo;
      [LocalizationCatalog(BaseName = "PoRich", DefaultLocale = "en")]
      public partial class PoRichCatalog;
      public static class Probe
      {
         public static string Run()
         {
            var en = PoRichCatalog.For("en");
            var desc = PoRichCatalog.Instance.KeyDescriptors.Single(static k => k.Key == "ui.title").Description;
            return $"{en.Ui.Title()}|{en.AutoOther(5)}|{desc}";
         }
      }
      """;

      var po = "\uFEFF"
         + "#. Main header\r\n"
         + "#. Second line\r\n"
         + "msgctxt \"ui\"\r\n"
         + "msgid \"ti\"\r\n"
         + "\"tle\"\r\n"
         + "msgstr \"Line1\\n\"\r\n"
         + "\"Line2\"\r\n"
         + "\r\n"
         + "msgid \"auto_other\"\r\n"
         + "msgid_plural \"auto_others\"\r\n"
         + "msgstr[0] \"# one\"\r\n";

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "PoRichDemoProject",
         source,
         [new InMemoryAdditionalText("PoRich.en.po", po)]);

      await Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var output = (string)asm.GetType("PoRichDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(output).IsEqualTo("Line1\nLine2|5 one|Main header Second line");
      }
      finally
      {
         ctx.Unload();
      }
   }
}
