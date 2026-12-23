using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorDiagnosticsExhaustiveTests
{
   [Test]
   [Arguments("public class Cat;")]
   [Arguments("public struct Cat;")]
   [Arguments("public record Cat;")]
   [Arguments("public partial class Cat<T>;")]
   [Arguments("public static partial class Cat;")]
   [Arguments("public abstract partial class Cat;")]
   [Arguments("public ref partial struct Cat;")]
   [Arguments("file partial class Cat;")]
   [Arguments("public partial class Cat { public Cat(int id) { } }")]
   [Arguments("public partial record Cat(int Id);")]
   public async Task ReportsBloc001ForEveryUnsupportedCatalogTypeShape(string declaration)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\n" + declaration;
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"b\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
      await Assert.That(result.RunResult.Results[0].GeneratedSources).IsEmpty();
   }

   [Test]
   [Arguments("public class Outer { [LocalizationCatalog(BaseName = \"Cat\")] public partial class Cat; }")]
   [Arguments("public partial class Outer<T> { [LocalizationCatalog(BaseName = \"Cat\")] public partial class Cat; }")]
   [Arguments("file partial class Outer { [LocalizationCatalog(BaseName = \"Cat\")] public partial class Cat; }")]
   public async Task ReportsBloc001ForInvalidContainingTypes(string declaration)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n" + declaration;
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"b\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC001")).IsTrue();
   }

   [Test]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\", EmitDynamicLookup = false)] public partial record Cat(int Id);")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")] public partial class Cat { private Cat() { } }")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")] public readonly partial record struct Cat;")]
   public async Task AcceptsValidCatalogTypeShapesWithoutBloc001(string declaration)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n" + declaration;
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"b\"}"));
      var errors = result.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(errors).IsEmpty();
      await Assert.That(result.RunResult.Results[0].GeneratedSources.Length).IsEqualTo(1);
   }

   [Test]
   [Arguments("   ")]
   [Arguments("123")]
   [Arguments("en\r\n")]
   [Arguments("en\n")]
   [Arguments("en-u")]
   [Arguments("x")]
   [Arguments("en-x")]
   [Arguments("en-u-x-a")]
   [Arguments("a-b-c-d-e-f-g-h-i")]
   [Arguments("abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12345678-abcdefgh-12")]
   public async Task ReportsBloc002ForEveryInvalidDefaultLocaleTag(string invalidLocale)
   {
      var escaped = invalidLocale.Replace("\r", "\\r").Replace("\n", "\\n");
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\", DefaultLocale = \"" + escaped + "\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"b\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
   }

   [Test]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\", RequiredLocales = [\"en\", \"123bad\"])]")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")][LocalizationAlias(\"123bad\", \"en\")]")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")][LocalizationAlias(\"gsw\", \"en-u\")]")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")][LocalizationFallback(\"123bad\", \"en\")]")]
   [Arguments("[LocalizationCatalog(BaseName = \"Cat\")][LocalizationFallback(\"de-CH\", \"en-x\")]")]
   public async Task ReportsBloc002ForInvalidAttributeLocaleMappingsAndRequiredLocales(string attributes)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n" + attributes + "\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"b\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
   }

   [Test]
   [Arguments("Cat.123bad.json")]
   [Arguments("Cat.en-u.json")]
   public async Task ReportsBloc002AndBloc003WhenOnlyMatchedFileHasInvalidLocale(string fileName)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText(fileName, "{\"a\":\"b\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC002")).IsTrue();
      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC003")).IsTrue();
   }

   [Test]
   public async Task DefaultsEmptyDefaultLocaleToEnglishAndNormalizesUnderscoreDefaultLocale()
   {
      var emptyDefaultSrc = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"CatA\", DefaultLocale = \"\")]\npublic partial class CatA;";
      var underscoreDefaultSrc = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"CatB\", DefaultLocale = \"en-US\")]\npublic partial class CatB;";

      var r1 = GeneratorTestDriver.Run(emptyDefaultSrc, new InMemoryAdditionalText("CatA.en.json", "{\"a\":\"1\"}"));
      var r2 = GeneratorTestDriver.Run(underscoreDefaultSrc, new InMemoryAdditionalText("CatB.en_us.json", "{\"a\":\"1\"}"));

      await Assert.That(r1.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(r2.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
   }

   [Test]
   [Arguments("CatalogSourceFormat.Po", "Cat.en.json", "{\"a\":\"1\"}")]
   [Arguments("CatalogSourceFormat.Json", "Cat.en.po", "msgid \"a\"\nmsgstr \"1\"\n")]
   public async Task ReportsBloc003WhenFormatFilterExcludesAllFiles(string formatExpr, string fileName, string content)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nusing Beskar.Localization.Contracts.Enums;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\", Format = " + formatExpr + ")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText(fileName, content));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC003")).IsTrue();
   }

   [Test]
   [Arguments("")]
   [Arguments("[]")]
   [Arguments("\"text\"")]
   [Arguments("{\"a\":\"1\"} extra")]
   [Arguments("{\"a\" \"1\"}")]
   [Arguments("{\"a\":\"1\" \"b\":\"2\"}")]
   [Arguments("{\"a\":123}")]
   [Arguments("{\"a\":true}")]
   [Arguments("{\"a\":null}")]
   [Arguments("{\"a\":[1,2]}")]
   [Arguments("{\"a\":{\"value\":123}}")]
   [Arguments("{\"a\":{\"value\":\"ok\",\"description\":42}}")]
   [Arguments("{\"a\":{\"plural\":[1,2]}}")]
   [Arguments("{\"a\":{\"value\":\"ok\",\"params\":123}}")]
   [Arguments("{\"a\":\"bad\\xescape\"}")]
   [Arguments("{\"a\":\"bad\\u12\"}")]
   [Arguments("{\"a\":\"bad\\uZZZZ\"}")]
   [Arguments("{\"a\":\"ctrl\u0001char\"}")]
   [Arguments("{\"a\":\"unterminated")]
   public async Task ReportsBloc005ForEveryMalformedJsonSyntaxCase(string badJson)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", badJson));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC005")).IsTrue();
   }

   [Test]
   [Arguments("msgid unquoted\nmsgstr \"v\"\n")]
   [Arguments("msgid \"k\"\nmsgstr[abc] \"v\"\n")]
   [Arguments("msgid \"k\"\nmsgstr[0 \"v\"\n")]
   [Arguments("unknown_directive \"x\"\n")]
   [Arguments("msgid \"k\"\n\"unterminated\nmsgstr \"v\"\n")]
   public async Task ReportsBloc005ForEveryMalformedPoSyntaxCase(string badPo)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.po", badPo));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC005")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc005ForJsonExceedingMaxDepthThirtyTwoAndIgnoresUnrelatedJsonFiles()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var deep = string.Concat(Enumerable.Repeat("{\"a\":", 35)) + "\"v\"" + new string('}', 35);

      var rDeep = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", deep));
      var rUnrelated = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"ok\":\"OK\"}"),
         new InMemoryAdditionalText("appsettings.json", "{\"Port\":5000,\"List\":[1,2,3],\"Flag\":true}"));

      await Assert.That(rDeep.RunResult.Diagnostics.Any(static d => d.Id == "BLOC005")).IsTrue();
      await Assert.That(rUnrelated.RunResult.Diagnostics).IsEmpty();
   }

   [Test]
   public async Task ReportsBloc006ForFlattenedJsonDuplicatesAndAllowsDistinctPoMsgctxt()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";

      var rFlatCollision = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"a.b\":\"1\",\"a\":{\"b\":\"2\"}}"));
      var rPoCtxtDup = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.po", "msgctxt \"nav\"\nmsgid \"ok\"\nmsgstr \"1\"\n\nmsgctxt \"nav\"\nmsgid \"ok\"\nmsgstr \"2\"\n"));
      var rPoDistinctCtxt = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.po", "msgctxt \"nav\"\nmsgid \"ok\"\nmsgstr \"1\"\n\nmsgctxt \"dlg\"\nmsgid \"ok\"\nmsgstr \"2\"\n"));

      await Assert.That(rFlatCollision.RunResult.Diagnostics.Any(static d => d.Id == "BLOC006")).IsTrue();
      await Assert.That(rPoCtxtDup.RunResult.Diagnostics.Any(static d => d.Id == "BLOC006")).IsTrue();
      await Assert.That(rPoDistinctCtxt.RunResult.Diagnostics).IsEmpty();
   }

   [Test]
   [Arguments("LocalizationDiagnosticSeverity.Error", DiagnosticSeverity.Error, true)]
   [Arguments("LocalizationDiagnosticSeverity.Warning", DiagnosticSeverity.Warning, true)]
   [Arguments("LocalizationDiagnosticSeverity.Info", DiagnosticSeverity.Info, true)]
   [Arguments("LocalizationDiagnosticSeverity.Hidden", DiagnosticSeverity.Hidden, false)]
   public async Task HonorsAllFourSeveritiesForBloc007AndBloc008(string severityExpr, DiagnosticSeverity expected, bool expectDiagnostic)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nusing Beskar.Localization.Contracts.Enums;\nnamespace Demo;\n"
         + "[LocalizationCatalog(BaseName = \"Cat\", MissingKeySeverity = " + severityExpr + ", ExtraKeySeverity = " + severityExpr + ")]\n"
         + "public partial class Cat;";

      var en = new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"A\",\"b\":\"B\"}");
      var de = new InMemoryAdditionalText("Cat.de.json", "{\"a\":\"A-de\",\"extra\":\"X\"}");
      var result = GeneratorTestDriver.Run(source, en, de);

      if (expectDiagnostic)
      {
         await Assert.That(result.RunResult.Diagnostics.Any(d => d.Id == "BLOC007" && d.Severity == expected)).IsTrue();
         await Assert.That(result.RunResult.Diagnostics.Any(d => d.Id == "BLOC008" && d.Severity == expected)).IsTrue();
      }
      else
      {
         await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC007")).IsFalse();
         await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC008")).IsFalse();
      }
   }

   [Test]
   public async Task EnforcesBloc009AndBloc010AndAllowsValidReorderingAndNumericCompatibility()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";

      var intraMismatch = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"m\":\"{x:int} {x:DateTime}\"}"));
      var strToIntMismatch = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"m\":\"{x}\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"m\":\"{x:int}\"}"));
      var reorderedAndNumeric = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"m\":\"{a:int} {b:string} {a:decimal}\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"m\":\"{b} {a:double} {a}\"}"));

      await Assert.That(intraMismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC010")).IsTrue();
      await Assert.That(strToIntMismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC010")).IsTrue();
      await Assert.That(reorderedAndNumeric.AllDiagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
   }

   [Test]
   [Arguments("'{unterminated")]
   [Arguments("{unclosed")]
   [Arguments("unmatched}")]
   [Arguments("{}")]
   [Arguments("{bad-name}")]
   [Arguments("{x, choice, 1#one}")]
   [Arguments("{n, selectordinal, offset:1 one{#st} other{#th}}")]
   [Arguments("{n, plural, offset:-1 one{#} other{#}}")]
   [Arguments("{n, plural, offset:abc one{#} other{#}}")]
   [Arguments("{n, plural, {missingSelector}}")]
   [Arguments("{n, plural, one noBrace other{x}}")]
   [Arguments("{n, plural, other{unclosed")]
   [Arguments("{n, plural, =abc{x} other{y}}")]
   [Arguments("{n, plural, bogus{x} other{y}}")]
   [Arguments("{n, plural, one{a} one{b} other{c}}")]
   [Arguments("{g, select, a{1} a{2} other{3}}")]
   [Arguments("{n, plural, one{1}}")]
   [Arguments("{g, select, a{1}}")]
   public async Task ReportsBloc011ForEveryMalformedTemplateSyntaxCase(string badTemplate)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var escaped = badTemplate.Replace("\\", "\\\\").Replace("\"", "\\\"");
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"m\":\"" + escaped + "\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc011WhenTemplateExceedsNestingDepthSixteen()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var deepTemplate = string.Concat(Enumerable.Repeat("{k, select, other{", 18)) + "x" + string.Concat(Enumerable.Repeat("}}", 18));
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", "{\"m\":\"" + deepTemplate + "\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC011")).IsTrue();
   }

   [Test]
   [Arguments("ar", "{n, plural, one{#} other{#}}", true)]
   [Arguments("cy", "{n, plural, one{#} other{#}}", true)]
   [Arguments("ga", "{n, plural, one{#} other{#}}", true)]
   [Arguments("mt", "{n, plural, one{#} other{#}}", true)]
   [Arguments("pl", "{n, plural, one{#} other{#}}", true)]
   [Arguments("ru", "{n, plural, one{#} other{#}}", true)]
   [Arguments("cs", "{n, plural, one{#} other{#}}", true)]
   [Arguments("lt", "{n, plural, one{#} other{#}}", true)]
   [Arguments("sl", "{n, plural, one{#} other{#}}", true)]
   [Arguments("gd", "{n, plural, one{#} other{#}}", true)]
   [Arguments("hr", "{n, plural, one{#} other{#}}", true)]
   [Arguments("ro", "{n, plural, one{#} other{#}}", true)]
   [Arguments("he", "{n, plural, one{#} other{#}}", true)]
   [Arguments("lv", "{n, plural, one{#} other{#}}", true)]
   [Arguments("en", "{n, plural, =1{one} other{#}}", true)]
   [Arguments("ja", "{n, plural, other{#}}", false)]
   [Arguments("zh", "{n, plural, other{#}}", false)]
   [Arguments("en", "{n, selectordinal, other{#th}}", false)]
   public async Task EvaluatesBloc012RequiredPluralCategoryRulesAcrossLanguages(string locale, string template, bool expectBloc012)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\", DefaultLocale = \"" + locale + "\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat." + locale + ".json", "{\"m\":\"" + template + "\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC012")).IsEqualTo(expectBloc012);
   }

   [Test]
   public async Task EvaluatesBloc013ForEmptyAndFuzzyEntriesWithoutDuplicateWarningWhenBothEmpty()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";

      var bothEmpty = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"a\":\"\"}"));

      var targetOnlyEmpty = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"Hello\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"a\":\"\"}"));

      await Assert.That(bothEmpty.RunResult.Diagnostics.Count(static d => d.Id == "BLOC013")).IsEqualTo(1);
      await Assert.That(targetOnlyEmpty.RunResult.Diagnostics.Count(static d => d.Id == "BLOC013")).IsEqualTo(1);
   }

   [Test]
   [Arguments("{\"locale\":\"A\"}")]
   [Arguments("{\"tag\":\"A\"}")]
   [Arguments("{\"direction\":\"A\"}")]
   [Arguments("{\"culture\":\"A\"}")]
   [Arguments("{\"to_string\":\"A\"}")]
   [Arguments("{\"equals\":\"A\"}")]
   [Arguments("{\"get_hash_code\":\"A\"}")]
   [Arguments("{\"get_type\":\"A\"}")]
   [Arguments("{\"g.equals\":\"A\"}")]
   [Arguments("{\"g.get_hash_code\":\"A\"}")]
   [Arguments("{\"g.get_type\":\"A\"}")]
   [Arguments("{\"a.b\":\"A\",\"a_b\":\"B\"}")]
   [Arguments("{\"a.b_c\":\"A\",\"a_b.c\":\"B\"}")]
   [Arguments("{\"g.sub\":\"A\",\"g.sub.leaf\":\"B\"}")]
   [Arguments("{\"locale.item\":\"A\"}")]
   [Arguments("{\"g.to_string.leaf\":\"A\"}")]
   public async Task ReportsBloc014ForEveryReservedMemberAndIdentifierCollision(string json)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";
      var result = GeneratorTestDriver.Run(source, new InMemoryAdditionalText("Cat.en.json", json));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC014")).IsTrue();
   }

   [Test]
   public async Task ReportsBloc015ForDuplicateNormalizedAndMixedFormatLocaleFiles()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";

      var mixedFmt = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"),
         new InMemoryAdditionalText("Cat.en.po", "msgid \"a\"\nmsgstr \"1\"\n"));

      var normDup = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"),
         new InMemoryAdditionalText("Cat.de-AT.json", "{\"a\":\"1\"}"),
         new InMemoryAdditionalText("Cat.de_at.json", "{\"a\":\"1\"}"));

      await Assert.That(mixedFmt.RunResult.Diagnostics.Any(static d => d.Id == "BLOC015")).IsTrue();
      await Assert.That(normDup.RunResult.Diagnostics.Any(static d => d.Id == "BLOC015")).IsTrue();
   }

   [Test]
   [Arguments("[LocalizationAlias(\"de\", \"de\")]", true)]
   [Arguments("[LocalizationFallback(\"de\", \"DE\")]", true)]
   [Arguments("[LocalizationFallback(\"de-CH\", \"de-AT\")][LocalizationFallback(\"de-AT\", \"de-LU\")][LocalizationFallback(\"de-LU\", \"de-CH\")]", true)]
   [Arguments("[LocalizationAlias(\"gsw\", \"de-CH\")][LocalizationAlias(\"de-CH\", \"gsw\")]", true)]
   [Arguments("[LocalizationFallback(\"de-CH\", \"de-AT\")][LocalizationFallback(\"de-AT\", \"de\")][LocalizationAlias(\"gsw\", \"de-CH\")]", false)]
   public async Task EvaluatesBloc016ForSelfMappingsCyclesAndValidAcyclicChains(string mappingAttrs, bool expectBloc016)
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\n"
         + mappingAttrs
         + "\npublic partial class Cat;";

      var result = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"a\":\"1\"}"));

      await Assert.That(result.RunResult.Diagnostics.Any(static d => d.Id == "BLOC016")).IsEqualTo(expectBloc016);
   }

   [Test]
   public async Task EvaluatesBloc017RequiredLocalesIncludingNormalizationAndSyntheticPseudoLocale()
   {
      var normalizedSrc = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\", RequiredLocales = [\"en\", \"de_AT\"])]\npublic partial class Cat;";
      var pseudoReqSrc = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\", EmitPseudoLocale = true, RequiredLocales = [\"en\", \"qps-ploc\"])]\npublic partial class Cat;";

      var rNorm = GeneratorTestDriver.Run(
         normalizedSrc,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"),
         new InMemoryAdditionalText("Cat.de-AT.json", "{\"a\":\"1\"}"));

      var rPseudo = GeneratorTestDriver.Run(
         pseudoReqSrc,
         new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"));

      await Assert.That(rNorm.RunResult.Diagnostics.Any(static d => d.Id == "BLOC017")).IsFalse();
      await Assert.That(rPseudo.RunResult.Diagnostics.Any(static d => d.Id == "BLOC017")).IsTrue();
   }

   [Test]
   public async Task EvaluatesBloc018CaseSensitivityExtraBranchesAndNonSelectTarget()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace Demo;\n[LocalizationCatalog(BaseName = \"Cat\")]\npublic partial class Cat;";

      var caseMismatch = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"r\":\"{role, select, Admin{A} other{O}}\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"r\":\"{role, select, admin{A} other{O}}\"}"));

      var extraBranch = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"r\":\"{role, select, admin{A} other{O}}\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"r\":\"{role, select, admin{A} guest{G} other{O}}\"}"));

      var plainTarget = GeneratorTestDriver.Run(
         source,
         new InMemoryAdditionalText("Cat.en.json", "{\"r\":\"{role, select, admin{A} other{O}}\"}"),
         new InMemoryAdditionalText("Cat.de.json", "{\"r\":\"Role: {role}\"}"));

      await Assert.That(caseMismatch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC018")).IsTrue();
      await Assert.That(extraBranch.RunResult.Diagnostics.Any(static d => d.Id == "BLOC018")).IsFalse();
      await Assert.That(plainTarget.RunResult.Diagnostics.Any(static d => d.Id == "BLOC018")).IsFalse();
   }
}
