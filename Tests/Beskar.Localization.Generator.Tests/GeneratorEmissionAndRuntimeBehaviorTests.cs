using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorEmissionAndRuntimeBehaviorTests
{
   [Test]
   [Arguments(true, true, true)]
   [Arguments(true, true, false)]
   [Arguments(true, false, true)]
   [Arguments(true, false, false)]
   [Arguments(false, true, true)]
   [Arguments(false, true, false)]
   [Arguments(false, false, true)]
   [Arguments(false, false, false)]
   public async Task CompilesAllEightEmissionFlagCombinationsWithExactApiSurface(
      bool emitNestedGroups,
      bool emitUtf8Methods,
      bool emitDynamicLookup)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace FlagsMatrix;\n"
         + "[LocalizationCatalog(BaseName = \"Cat\", DefaultLocale = \"en\""
         + ", EmitNestedGroups = " + (emitNestedGroups ? "true" : "false")
         + ", EmitUtf8Methods = " + (emitUtf8Methods ? "true" : "false")
         + ", EmitDynamicLookup = " + (emitDynamicLookup ? "true" : "false")
         + ")]\npublic partial class Cat;";

      var result = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"staticMsg\":\"Hello\",\"auth\":{\"greet\":\"Hi {name}\"}}"));

      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      var generated = result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString();

      await Assert.That(errors).IsEmpty();
      await Assert.That(generated.Contains("struct Bound")).IsEqualTo(emitNestedGroups);
      await Assert.That(generated.Contains("WriteStaticMsgUtf8")).IsEqualTo(emitUtf8Methods);
      await Assert.That(generated.Contains("ILocalizationCatalog")).IsEqualTo(emitDynamicLookup);
      await Assert.That(generated.Contains("public static readonly Cat Instance")).IsEqualTo(emitDynamicLookup);
   }

   [Test]
   [Arguments("public")]
   [Arguments("internal")]
   [Arguments("protected")]
   [Arguments("protected internal")]
   [Arguments("private protected")]
   [Arguments("private")]
   public async Task PreservesEveryNestedAccessibilityModifierCleanly(string accessModifier)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace AccessDemo;\n"
         + "public partial class Outer\n{\n"
         + "   [LocalizationCatalog(BaseName = \"Cat\", DefaultLocale = \"en\")]\n"
         + "   " + accessModifier + " partial class NestedCat;\n"
         + "}\n";

      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"ok\":\"OK\"}"));
      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString()).Contains(accessModifier + " partial class NestedCat");
   }

   [Test]
   public async Task CompilesAndExecutesGlobalNamespaceAndThreeLevelNestedCatalogs()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      [LocalizationCatalog(BaseName = "GlobalCat", DefaultLocale = "en")]
      public partial class GlobalCatalog;

      public partial class LevelOne
      {
         internal partial struct LevelTwo
         {
            public partial record LevelThree
            {
               [LocalizationCatalog(BaseName = "GlobalCat", DefaultLocale = "en")]
               public readonly partial record struct DeepCatalog;
            }
         }
      }

      public static class GlobalProbe
      {
         public static string Run()
            => $"{GlobalCatalog.For("en").Ping()}|{LevelOne.LevelTwo.LevelThree.DeepCatalog.For("en").Ping()}";
      }
      """;

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "GlobalNsProject",
         source,
         [new InMemoryAdditionalText("GlobalCat.en.json", "{\"ping\":\"Pong\"}")]);

      await Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var generatedGlobal = compiled.RunResult.Results[0].GeneratedSources.Single(static s => s.HintName == "GlobalCatalog.Localization.g.cs").SourceText.ToString();
      await Assert.That(generatedGlobal.Contains("namespace ")).IsFalse();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var result = (string)asm.GetType("GlobalProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("Pong|Pong");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task UsesZeroAllocationSwitchExpressionFastPathForPureStaticLiterals()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace FastStaticDemo;\n[LocalizationCatalog(BaseName = \"Fast\", DefaultLocale = \"en\")]\npublic partial class FastCatalog;";

      var result = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Fast.en.json", "{\"plain\":\"Hello\",\"dyn\":\"Hello {name}\"}"),
         new InMemoryAdditionalText("Fast.de.json", "{\"plain\":\"Hallo\",\"dyn\":\"Hallo {name}\"}"));

      var generated = result.RunResult.Results[0].GeneratedSources[0].SourceText.ToString();
      var plainStart = generated.IndexOf("public static string FormatPlain(", StringComparison.Ordinal);
      var plainEnd = generated.IndexOf("public static ", plainStart + 1, StringComparison.Ordinal);
      var plainBody = plainEnd > plainStart ? generated.Substring(plainStart, plainEnd - plainStart) : generated.Substring(plainStart);

      await Assert.That(result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(plainBody).Contains("return locale switch");
      await Assert.That(plainBody).DoesNotContain("CharBufferWriterPool.Rent");
   }

   [Test]
   public async Task DisambiguatesDuplicateSanitizedAndKeywordParameterNamesCleanly()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace ParamDemo;
      [LocalizationCatalog(BaseName = "Param", DefaultLocale = "en")]
      public partial class ParamCatalog;
      public static class Probe
      {
         public static string Run()
            => ParamCatalog.For("en").Combo("a", "b", "c", "d", "e", "f", "g");
      }
      """;

      var json = "{\"combo\":\"{foo_bar}|{fooBar}|{event}|{ref}|{out}|{params}|{default}\"}";
      var compiled = GeneratorTestDriver.CompileAndEmit("ParamDemoProject", source, [new InMemoryAdditionalText("Param.en.json", json)]);

      await Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var output = (string)asm.GetType("ParamDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(output).IsEqualTo("a|b|c|d|e|f|g");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task CompilesAndExecutesComplexPluralSelectOrdinalDecimalLongAndNestedBlocks()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace ComplexIcuDemo;
      [LocalizationCatalog(BaseName = "Icu", DefaultLocale = "en")]
      public partial class IcuCatalog;
      [LocalizationCatalog(BaseName = "Welsh", DefaultLocale = "cy")]
      public partial class WelshCatalog;
      public static class Probe
      {
         public static string Run()
         {
            var en = IcuCatalog.For("en");
            var cy = WelshCatalog.For("cy");
            return string.Join("|",
            [
               en.DecPlural(1.0m),
               en.DecPlural(1.5m),
               en.NegExact(-1L),
               en.OtherOnlyPlural(7),
               en.OtherOnlySelect("any"),
               en.NestedPlural(1, 2),
               en.NestedSelect("a", "b"),
               en.HashLiteral(),
               cy.Rank(0),
               cy.Rank(1),
               cy.Rank(2),
               cy.Rank(3),
               cy.Rank(5),
               cy.Rank(10)
            ]);
         }
      }
      """;

      var enJson = "{"
         + "\"dec_plural\":{\"value\":\"{n, plural, =1{exact one} one{# one} other{# other}}\",\"params\":{\"n\":\"decimal\"}},"
         + "\"neg_exact\":{\"value\":\"{n, plural, =-1{minus one} one{# one} other{# other}}\",\"params\":{\"n\":\"long\"}},"
         + "\"other_only_plural\":\"{n, plural, other{only #}}\","
         + "\"other_only_select\":\"{k, select, other{always}}\","
         + "\"nested_plural\":\"{a, plural, one{{b, plural, one{1-1} other{1-#}}} other{{b, plural, one{#-1} other{many-#}}}}\","
         + "\"nested_select\":\"{a, select, a{{b, select, b{AB} other{AX}}} other{OTHER}}\","
         + "\"hash_literal\":\"Item #42\""
         + "}";

      var cyJson = "{\"rank\":\"{n, selectordinal, zero{#z} one{#o} two{#t} few{#f} many{#m} other{#x}}\"}";

      var compiled = GeneratorTestDriver.CompileAndEmit(
         "ComplexIcuProject",
         source,
         [
            new InMemoryAdditionalText("Icu.en.json", enJson),
            new InMemoryAdditionalText("Welsh.cy.json", cyJson)
         ]);

      await Assert.That(compiled.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var asm = GeneratorTestDriver.LoadSingleAssembly(compiled.AssemblyBytes, out var ctx);

      try
      {
         var output = (string)asm.GetType("ComplexIcuDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(output).IsEqualTo("exact one|1.5 other|minus one|only 7|always|1-2|AB|Item #42|0z|1o|2t|3f|5m|10x");
      }
      finally
      {
         ctx.Unload();
      }
   }

   [Test]
   public async Task ExecutesFullGeneratedCatalogInterfaceMetadataFallbacksCoverageAndSpecialEscapes()
   {
      var source = """
      using System;
      using System.Buffers;
      using System.Text;
      using Beskar.Localization.Contracts.Attributes;
      using Beskar.Localization.Contracts.Enums;
      using Beskar.Localization.Contracts.Interfaces;
      using Beskar.Localization.Contracts.Models;

      namespace RuntimeCatalogDemo;

      [Obsolete("Deprecated catalog")]
      [LocalizationCatalog(BaseName = "Meta", DefaultLocale = "en", MissingKeySeverity = LocalizationDiagnosticSeverity.Warning)]
      [LocalizationFallback("de-CH", "de")]
      [LocalizationAlias("gsw", "de-CH")]
      public partial class MetaCatalog;

      public static class Probe
      {
         public static string Run()
         {
            ILocalizationCatalog cat = MetaCatalog.Instance;
            var outOfRangeTag = MetaCatalog.GetLocaleTag((MetaCatalog.Locale)999).Canonical;
            var resolvedAlias = cat.ResolveLocale("gsw").Canonical;
            var okTry = MetaCatalog.TryResolveLocale("gsw", out var mappedLocale);
            var cultureName = MetaCatalog.GetCulture(MetaCatalog.Locale.De).TwoLetterISOLanguageName;
            var dir = MetaCatalog.GetDirection(MetaCatalog.Locale.En);
            var negChar = cat.NegotiateAcceptLanguage("gsw;q=0.9, en;q=0.5".AsSpan()).Canonical;
            var negUtf8 = cat.NegotiateAcceptLanguage("gsw;q=0.9, en;q=0.5"u8).Canonical;

            var cBuf = new ArrayBufferWriter<char>(128);
            var uBuf = new ArrayBufferWriter<byte>(128);
            var f1 = cat.TryFormat("de", MetaCatalog.Keys.Special, cBuf);
            var f2 = cat.TryFormatUtf8("de", MetaCatalog.Keys.Special, uBuf);
            var parity = cBuf.WrittenSpan.ToString() == Encoding.UTF8.GetString(uBuf.WrittenSpan);

            var report = cat.GetCoverageReport();
            var deMissing = report.MissingKeysByLocale[LocaleTag.Parse("de")].Count;
            var fallbackRaw = cat.GetString("de", MetaCatalog.Keys.OnlyEn);
            var unknownRaw = cat.GetString("de", "nope");

            return $"{outOfRangeTag}|{resolvedAlias}|{okTry}|{mappedLocale}|{cultureName}|{dir}|{negChar}|{negUtf8}|{f1}|{f2}|{parity}|{report.IsComplete}|{deMissing}|{fallbackRaw}|{unknownRaw}";
         }
      }
      """;

      var enJson = "{"
         + "\"special\":{\"value\":\"Line\\u2028Sep\\u2029Null\\u0000Bell\\u0007🚀\",\"description\":\"Xml <tag> & \\\"quote\\\"\\nline2\"},"
         + "\"only_en\":\"English only\""
         + "}";

      var deJson = "{\"special\":\"Line\\u2028Sep\\u2029Null\\u0000Bell\\u0007🚀\"}";

      var compilation = GeneratorTestDriver.CreateCompilation(
         source,
         nullableOptions: NullableContextOptions.Disable,
         documentationMode: DocumentationMode.Diagnose,
         assemblyName: "RuntimeCatalogDemoProject");

      var driver = GeneratorTestDriver.CreateDriver(
         new InMemoryAdditionalText("Meta.en.json", enJson),
         new InMemoryAdditionalText("Meta.de.json", deJson));

      driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);
      using var peStream = new MemoryStream();
      var emit = outputCompilation.Emit(peStream);

      var errors = genDiagnostics.AddRange(emit.Diagnostics).Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();
      await Assert.That(errors).IsEmpty();
      await Assert.That(emit.Success).IsTrue();

      var asm = GeneratorTestDriver.LoadSingleAssembly(peStream.ToArray(), out var ctx);

      try
      {
         var result = (string)asm.GetType("RuntimeCatalogDemo.Probe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("en|de|True|De|de|LeftToRight|de|de|True|True|True|False|1|English only|nope");
      }
      finally
      {
         ctx.Unload();
      }
   }
}
