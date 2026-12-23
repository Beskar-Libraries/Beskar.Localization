using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorEdgeCasesTests
{
   [Test]
   public async Task CompilesAndExecutesPluralWithNestedSelectPreservingPluralHash()
   {
      var source = """
      using System.Buffers;
      using System.Text;
      using Beskar.Localization.Contracts.Attributes;

      namespace NestedSelectPluralDemo;

      [LocalizationCatalog(BaseName = "Nested", DefaultLocale = "en")]
      public partial class NestedCatalog;

      public static class Probe
      {
         public static string Run()
         {
            var s1 = NestedCatalog.For("en").Summary(1, "female");
            var s2 = NestedCatalog.For("en").Summary(5, "male");
            var s3 = NestedCatalog.For("en").Summary(3, "other");
            var utf8 = new ArrayBufferWriter<byte>(128);
            NestedCatalog.For("en").WriteSummaryUtf8(utf8, 5, "female");
            return $"{s1}|{s2}|{s3}|{Encoding.UTF8.GetString(utf8.WrittenSpan)}";
         }
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText(
            "Nested.en.json",
            """{"summary":"{count, plural, offset:1 =0{Nobody} one{{gender, select, female{She + # other} male{He + # other} other{They + # other}}} other{{gender, select, female{She + # others} male{He + # others} other{They + # others}}}}"}""")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("NestedSelectPluralProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("NestedSelectPluralDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("She + 0 others|He + 4 others|They + 2 others|She + 4 others");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task CompilesAndExecutesBufferPlaceholderCSharpKeywordsAndNumericPlaceholders()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      namespace KeywordDemo;

      [LocalizationCatalog(BaseName = "Kw", DefaultLocale = "en")]
      public partial class KeywordCatalog;

      public static class Probe
      {
         public static string Run()
         {
            var b = KeywordCatalog.For("en");
            return $"{b.Class("buf", "cls", "w", "loc", "esc", "a", "b")}|{b._123()}|{b.Item()}";
         }
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText(
            "Kw.en.json",
            """{"class":"{buffer}|{class}|{writer}|{locale}|{escapeMode}|{0}|{1}","123":"NumericKey","---":"DashKey"}""")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("KeywordDemoProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("KeywordDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("buf|cls|w|loc|esc|a|b|NumericKey|DashKey");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task HandlesNestedJsonGroupsNamedValueAndPluralPlusCommentsBomAndStructuredParams()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      namespace JsonEdgeDemo;

      [LocalizationCatalog(BaseName = "JsonEdge", DefaultLocale = "en")]
      public partial class JsonEdgeCatalog;

      public static class Probe
      {
         public static string Run()
         {
            var b = JsonEdgeCatalog.For("en");
            return $"{b.Metric.Value.Label()}|{b.Metric.Value.Unit()}|{b.Metric.Plural.Title()}|{b.Structured.Total(42)}";
         }
      }
      """;

      var jsonWithBomAndComments = "\uFEFF{\n"
         + "  // single-line comment\n"
         + "  \"metric\": {\n"
         + "    /* multi-line comment */\n"
         + "    \"value\": {\n"
         + "      \"label\": \"Amount\",\n"
         + "      \"unit\": \"USD\"\n"
         + "    },\n"
         + "    \"plural\": {\n"
         + "      \"title\": \"Plural Group\"\n"
         + "    }\n"
         + "  },\n"
         + "  \"structured\": {\n"
         + "    \"total\": {\n"
         + "      \"value\": \"Count={n}\",\n"
         + "      \"description\": \"Total <count> & summary\",\n"
         + "      \"params\": { \"n\": \"int\" }\n"
         + "    }\n"
         + "  }\n"
         + "}\n";

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "JsonEdgeProject",
         source,
         [new InMemoryAdditionalText("JsonEdge.en.json", jsonWithBomAndComments)]);

      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("JsonEdgeDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Amount|USD|Plural Group|Count=42");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task CompilesEmptyCatalogSingleLocaleAndDisabledEmissionFlags()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      namespace FlagsDemo;

      [LocalizationCatalog(BaseName = "EmptyCat", DefaultLocale = "en")]
      public partial class EmptyCatalog;

      [LocalizationCatalog(BaseName = "MinimalCat", DefaultLocale = "en", EmitDynamicLookup = false, EmitNestedGroups = false, EmitUtf8Methods = false)]
      public partial class MinimalCatalog;

      [LocalizationCatalog(BaseName = "NoUtf8Cat", DefaultLocale = "en", EmitUtf8Methods = false, EmitPseudoLocale = true)]
      public partial class NoUtf8DynamicCatalog;

      public static class Probe
      {
         public static string Run()
         {
            var emptyCount = EmptyCatalog.Instance.KeyDescriptors.Count;
            var emptyCoverage = EmptyCatalog.Instance.GetCoverageReport().IsComplete;
            var minText = MinimalCatalog.FormatHello(MinimalCatalog.Locale.En, "Ada");
            var explicitPseudo = NoUtf8DynamicCatalog.For(NoUtf8DynamicCatalog.Locale.QpsPloc).Hello("Ada");
            return $"{emptyCount}|{emptyCoverage}|{minText}|{explicitPseudo}";
         }
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("EmptyCat.en.json", "{}"),
         new InMemoryAdditionalText("MinimalCat.en.json", """{"hello":"Hi {name}"}"""),
         new InMemoryAdditionalText("NoUtf8Cat.en.json", """{"hello":"Hi {name}"}"""),
         new InMemoryAdditionalText("NoUtf8Cat.qps-ploc.json", """{"hello":"Custom Pseudo {name}"}""")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("FlagsDemoProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("FlagsDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("0|True|Hi Ada|Custom Pseudo Ada");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task CompilesAndMatchesCharAndUtf8OutputsForUnicodeEmojisEscapesAndQuotes()
   {
      var source = """
      using System.Buffers;
      using System.Text;
      using Beskar.Localization.Contracts.Attributes;

      namespace UnicodeDemo;

      [LocalizationCatalog(BaseName = "Uni", DefaultLocale = "en")]
      public partial class UniCatalog;

      public static class Probe
      {
         public static bool VerifyParity()
         {
            var charBuf = new ArrayBufferWriter<char>(256);
            var utf8Buf = new ArrayBufferWriter<byte>(256);
            UniCatalog.For("en").WriteRich(charBuf, "Ada 🚀");
            UniCatalog.For("en").WriteRichUtf8(utf8Buf, "Ada 🚀");
            var charText = charBuf.WrittenSpan.ToString();
            var utf8Text = Encoding.UTF8.GetString(utf8Buf.WrittenSpan);
            var literal = UniCatalog.For("en").Escaped();
            return charText == utf8Text
               && charText == "🚀 \"Hello\" \\ 'Ada 🚀'\nLine2\t{braces}"
               && literal == "Use 'quotes' and {literal} & {braces}";
         }
      }
      """;

      var json = """
      {
        "rich": "🚀 \"Hello\" \\ ''{user}''\nLine2\t{{braces}}",
        "escaped": "Use ''quotes'' and '{literal}' & {{braces}}"
      }
      """;

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "UnicodeDemoProject",
         source,
         [new InMemoryAdditionalText("Uni.en.json", json)]);

      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var ok = (bool)asm.GetType("UnicodeDemo.Probe")!.GetMethod("VerifyParity")!.Invoke(null, null)!;
         await Assert.That(ok).IsTrue();
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task ReportsBloc001ForStaticAbstractRefStructFileLocalAndPositionalRecordTypes()
   {
      var staticSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Bad;
      [LocalizationCatalog]
      public static partial class StaticCat;
      """;

      var abstractSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Bad;
      [LocalizationCatalog]
      public abstract partial class AbstractCat;
      """;

      var refStructSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Bad;
      [LocalizationCatalog]
      public ref partial struct RefCat;
      """;

      var fileLocalSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Bad;
      [LocalizationCatalog]
      file partial class FileCat;
      """;

      var positionalRecordSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Bad;
      [LocalizationCatalog]
      public partial record PositionalRecordCat(int Id);
      """;

      var r1 = GeneratorTestDriver.Run(staticSrc, new InMemoryAdditionalText("StaticCat.en.json", """{"a":"1"}"""));
      var r2 = GeneratorTestDriver.Run(abstractSrc, new InMemoryAdditionalText("AbstractCat.en.json", """{"a":"1"}"""));
      var r3 = GeneratorTestDriver.Run(refStructSrc, new InMemoryAdditionalText("RefCat.en.json", """{"a":"1"}"""));
      var r4 = GeneratorTestDriver.Run(fileLocalSrc, new InMemoryAdditionalText("FileCat.en.json", """{"a":"1"}"""));
      var r5 = GeneratorTestDriver.Run(positionalRecordSrc, new InMemoryAdditionalText("PositionalRecordCat.en.json", """{"a":"1"}"""));

      await Assert.That(r1.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r2.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r3.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r4.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(r5.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc014ForKeySuffixUtf8SuffixWritePrefixGroupStructAndObjectMemberCollisions()
   {
      var src = """
      using Beskar.Localization.Contracts.Attributes;
      namespace ColDemo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var keySuffix = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"foo":"A","foo_key":"B"}"""));
      var utf8Suffix = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"foo":"A","foo_utf8":"B"}"""));
      var writePrefix = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"g.item":"A","g.write_item":"B"}"""));
      var groupStruct = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"auth.errors.a":"A","auth_errors.b":"B"}"""));
      var objectMember = GeneratorTestDriver.Run(src, new InMemoryAdditionalText("Cat.en.json", """{"g.to_string":"A"}"""));

      await Assert.That(keySuffix.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(utf8Suffix.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(writePrefix.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(groupStruct.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
      await Assert.That(objectMember.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc016ForCrossCyclesBloc002ForControlCharsAndBloc011ForIcuSyntaxErrors()
   {
      var crossCycleSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace CycleDemo;
      [LocalizationCatalog]
      [LocalizationAlias("de-CH", "de-AT")]
      [LocalizationFallback("de-AT", "de-CH")]
      public partial class CrossCycleCat;
      """;

      var controlCharSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace CycleDemo;
      [LocalizationCatalog(DefaultLocale = "en\r\n")]
      public partial class BadLocaleCat;
      """;

      var catSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace CycleDemo;
      [LocalizationCatalog]
      public partial class Cat;
      """;

      var rCross = GeneratorTestDriver.Run(crossCycleSrc, new InMemoryAdditionalText("CrossCycleCat.en.json", """{"a":"1"}"""));
      var rCtrl = GeneratorTestDriver.Run(controlCharSrc, new InMemoryAdditionalText("BadLocaleCat.en.json", """{"a":"1"}"""));
      var rOrdinalOffset = GeneratorTestDriver.Run(catSrc, new InMemoryAdditionalText("Cat.en.json", """{"a":"{n, selectordinal, offset:1 one{#st} other{#th}}"}"""));
      var rDupBranch = GeneratorTestDriver.Run(catSrc, new InMemoryAdditionalText("Cat.en.json", """{"a":"{n, plural, one{1} one{2} other{n}}"}"""));
      var rMissingSelectOther = GeneratorTestDriver.Run(catSrc, new InMemoryAdditionalText("Cat.en.json", """{"a":"{g, select, female{She}}"}"""));
      var rBadIcuKind = GeneratorTestDriver.Run(catSrc, new InMemoryAdditionalText("Cat.en.json", """{"a":"{x, spellout, default}"}"""));
      var rBadPoDirective = GeneratorTestDriver.Run(catSrc, new InMemoryAdditionalText("Cat.en.po", "msgid_bad \"x\"\nmsgstr \"y\"\n"));

      await Assert.That(rCross.RunResult.Diagnostics.Any(static d => d.Id == "BLOC016")).IsTrue();
      await Assert.That(rCtrl.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
      await Assert.That(rOrdinalOffset.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
      await Assert.That(rDupBranch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
      await Assert.That(rMissingSelectOther.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
      await Assert.That(rBadIcuKind.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
      await Assert.That(rBadPoDirective.RunResult.Diagnostics.Any(static d => d.Id == "BLOC005")).IsTrue();
   }

   [Test]
   public async Task HonorsHiddenAndInfoDiagnosticSeveritiesAcrossRules()
   {
      var src = """
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Contracts.Enums;

      namespace SevDemo;

      [LocalizationCatalog(
         MissingKeySeverity = LocalizationDiagnosticSeverity.Hidden,
         ExtraKeySeverity = LocalizationDiagnosticSeverity.Info,
         MissingPluralCategorySeverity = LocalizationDiagnosticSeverity.Hidden,
         FuzzyOrEmptySeverity = LocalizationDiagnosticSeverity.Info)]
      public partial class SevCatalog;
      """;

      var en = new InMemoryAdditionalText("SevCatalog.en.json", """{"a":"A","b":"","items":"{c, plural, one{#} other{#}}"}""");
      var pl = new InMemoryAdditionalText("SevCatalog.pl.json", """{"items":"{c, plural, one{#} other{#}}","extra":"X"}""");

      var result = GeneratorTestDriver.Run(src, en, pl);
      var diags = result.RunResult.Diagnostics;

      await Assert.That(diags.Any(static d => d.Id == "BLOC007")).IsFalse();
      await Assert.That(diags.Any(static d => d.Id == "BLOC012")).IsFalse();
      await Assert.That(diags.Any(static d => d.Id == "BLOC008" && d.Severity == DiagnosticSeverity.Info)).IsTrue();
      await Assert.That(diags.Any(static d => d.Id == "BLOC013" && d.Severity == DiagnosticSeverity.Info)).IsTrue();
      await Assert.That(result.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(1);
   }

   [Test]
   public async Task CompilesAndExecutesAllTypedPlaceholdersIcuFormattersNumericPromotionAndPoHeaderLocale()
   {
      var source = """
      using System;
      using System.Buffers;
      using System.Globalization;
      using System.Text;
      using Beskar.Localization.Contracts.Attributes;

      namespace AllTypesDemo;

      [LocalizationCatalog(BaseName = "AllTypes", DefaultLocale = "en")]
      public partial class AllTypesCatalog;

      [LocalizationCatalog(BaseName = "PoHeaderCat", DefaultLocale = "en")]
      public partial class PoHeaderCatalog;

      public static class Probe
      {
         public static string Run()
         {
            var dt = new DateTime(2026, 12, 23, 14, 30, 0, DateTimeKind.Utc);
            var dto = new DateTimeOffset(2026, 12, 23, 14, 30, 0, TimeSpan.Zero);
            var dOnly = new DateOnly(2026, 12, 23);
            var tOnly = new TimeOnly(14, 30, 45);
            var guid = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", CultureInfo.InvariantCulture);

            var charBuf = new ArrayBufferWriter<char>(256);
            var utf8Buf = new ArrayBufferWriter<byte>(256);
            var en = AllTypesCatalog.For("en");

            en.WriteEverything(charBuf, "Ada", 7, 9000000000L, 0.25, 19.99m, dt, dto, dOnly, tOnly, guid, true);
            en.WriteEverythingUtf8(utf8Buf, "Ada", 7, 9000000000L, 0.25, 19.99m, dt, dto, dOnly, tOnly, guid, true);

            var promoted = en.Promoted(2.5);
            var poDe = PoHeaderCatalog.For("de").Greet("Ada");
            var charText = charBuf.WrittenSpan.ToString();
            var utf8Text = Encoding.UTF8.GetString(utf8Buf.WrittenSpan);

            return $"{charText == utf8Text}|{promoted}|{poDe}|{charText.Contains("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee")}|{charText.Contains("true")}";
         }
      }
      """;

      var allTypesJson = """
      {
        "everything": "{s}|{i:int:D2}|{l:long}|{p, number, percent}|{amt, number, currency}|{dt:DateTime:yyyy-MM-dd}|{dto, date, short}|{d:DateOnly:yyyy-MM-dd}|{t:TimeOnly:HH:mm}|{g:Guid:D}|{b:bool}",
        "promoted": "{count, plural, one{# item} other{# items}} ({count:double:F1})"
      }
      """;

      AdditionalText[] files =
      [
         new InMemoryAdditionalText("AllTypes.en.json", allTypesJson),
         new InMemoryAdditionalText("PoHeaderCat/en.po", "msgid \"greet\"\nmsgstr \"Hi {name}\"\n"),
         new InMemoryAdditionalText("PoHeaderCat/messages.po", "msgid \"\"\nmsgstr \"\"\n\"Language: de\\n\"\n\nmsgid \"greet\"\nmsgstr \"Hallo {name}\"\n")
      ];

      var compiled = GeneratorTestDriver.CompileAndEmit("AllTypesDemoProject", source, files);
      var errors = compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("AllTypesDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("True|2.5 items (2.5)|Hallo Ada|True|True");
      }
      finally
      {
         ctx.Unload();
      }
   }
}
