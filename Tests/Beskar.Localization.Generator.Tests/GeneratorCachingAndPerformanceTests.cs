using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorCachingAndPerformanceTests
{
   [Test]
   public async Task IsolatesMultiCatalogIncrementalCachingWhenEditingSingleCatalogLocaleFile()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;

      namespace MultiCacheDemo;

      [LocalizationCatalog(BaseName = "CatalogA", DefaultLocale = "en")]
      public partial class CatalogA;

      [LocalizationCatalog(BaseName = "CatalogB", DefaultLocale = "en")]
      public partial class CatalogB;
      """;

      var aEn = new InMemoryAdditionalText("Locales/CatalogA.en.json", """{"msg":"Hello A {name}"}""");
      var aDe = new InMemoryAdditionalText("Locales/CatalogA.de.json", """{"msg":"Hallo A {name}"}""");
      var bEn = new InMemoryAdditionalText("Locales/CatalogB.en.json", """{"msg":"Hello B {name}"}""");
      var bDeV1 = new InMemoryAdditionalText("Locales/CatalogB.de.json", """{"msg":"Hallo B {name}"}""");
      var bDeV2 = new InMemoryAdditionalText("Locales/CatalogB.de.json", """{"msg":"Servus B {name}"}""");

      var compilation = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(aEn, aDe, bEn, bDeV1);

      driver = driver.RunGenerators(compilation);
      var run1 = driver.GetRunResult().Results[0];
      await Assert.That(run1.Diagnostics).IsEmpty();
      await Assert.That(run1.GeneratedSources.Length).IsEqualTo(2);

      driver = driver.ReplaceAdditionalText(bDeV1, bDeV2);
      driver = driver.RunGenerators(compilation);
      var run2 = driver.GetRunResult().Results[0];

      var parsedOutputs = run2.TrackedSteps[LocalizationGenerator.StepParsedFiles].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(parsedOutputs.Count(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsEqualTo(3);
      await Assert.That(parsedOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);

      var matchedOutputs = run2.TrackedSteps[LocalizationGenerator.StepMatchedCatalogInputs].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(matchedOutputs.Count(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsEqualTo(1);
      await Assert.That(matchedOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);

      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(compiledOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(1);
      await Assert.That(compiledOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);

      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(sourceOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(1);
      await Assert.That(sourceOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);
   }

   [Test]
   public async Task KeepsAllCatalogsCachedWhenUnrelatedAdditionalJsonFilesChange()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace AppDemo;
      [LocalizationCatalog(BaseName = "App", DefaultLocale = "en")]
      public partial class AppCatalog;
      """;

      var en = new InMemoryAdditionalText("Locales/App.en.json", """{"hello":"Hello"}""");
      var de = new InMemoryAdditionalText("Locales/App.de.json", """{"hello":"Hallo"}""");
      var settingsV1 = new InMemoryAdditionalText("appsettings.json", """{"Logging":{"LogLevel":{"Default":"Information"}},"Port":5000,"Features":[true,false]}""");
      var settingsV2 = new InMemoryAdditionalText("appsettings.json", """{"Logging":{"LogLevel":{"Default":"Debug"}},"Port":5001,"Features":[true]}""");

      var compilation = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(en, de, settingsV1);

      driver = driver.RunGenerators(compilation);
      var run1 = driver.GetRunResult().Results[0];
      await Assert.That(run1.Diagnostics).IsEmpty();
      await Assert.That(run1.GeneratedSources.Length).IsEqualTo(1);

      driver = driver.ReplaceAdditionalText(settingsV1, settingsV2);
      driver = driver.RunGenerators(compilation);
      var run2 = driver.GetRunResult().Results[0];

      await Assert.That(run2.Diagnostics).IsEmpty();

      var matchedOutputs = run2.TrackedSteps[LocalizationGenerator.StepMatchedCatalogInputs].SelectMany(static s => s.Outputs).ToArray();
      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(matchedOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(compiledOutputs.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();
      await Assert.That(sourceOutputs.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();
   }

   [Test]
   public async Task SkipsSourceReEmissionWhenDeclarationLinesOrJsonFormattingShiftWithoutSemanticChanges()
   {
      var sourceV1 = """
      using Beskar.Localization.Contracts.Attributes;
      namespace ShiftDemo;
      [LocalizationCatalog(BaseName = "Shift", DefaultLocale = "en")]
      public partial class ShiftCatalog;
      """;

      var sourceV2 = "using Beskar.Localization.Contracts.Attributes;\n\n\n\nnamespace ShiftDemo;\n\n\n\n[LocalizationCatalog(BaseName = \"Shift\", DefaultLocale = \"en\")]\npublic partial class ShiftCatalog;\n";

      var enV1 = new InMemoryAdditionalText("Shift.en.json", """{"hello":"Hello {user}"}""");
      var enV2 = new InMemoryAdditionalText("Shift.en.json", "{\n\n   \"hello\": \"Hello {user}\"\n}\n");

      var compilation1 = GeneratorTestDriver.CreateCompilation(sourceV1);
      var driver = GeneratorTestDriver.CreateDriver(enV1);
      driver = driver.RunGenerators(compilation1);

      var compilation2 = compilation1.ReplaceSyntaxTree(
         compilation1.SyntaxTrees[0],
         CSharpSyntaxTree.ParseText(sourceV2, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), path: "TestCatalog.cs"));

      driver = driver.ReplaceAdditionalText(enV1, enV2);
      driver = driver.RunGenerators(compilation2);
      var run2 = driver.GetRunResult().Results[0];

      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(compiledOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(sourceOutputs.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();
   }

   [Test]
   public async Task RejectsManyUnrelatedAttributedDeclarationsEarlyWithoutInvalidatingCachedCatalogs()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace FastPathDemo;
      [LocalizationCatalog(BaseName = "Fast", DefaultLocale = "en")]
      public partial class FastCatalog;
      """;

      var sb = new StringBuilder();
      sb.AppendLine("using System;");
      sb.AppendLine("namespace FastPathDemo;");

      for (var i = 0; i < 40; i++)
      {
         sb.Append("[Obsolete(\"n\")] public sealed class PlainType");
         sb.Append(i.ToString(CultureInfo.InvariantCulture));
         sb.AppendLine(" { public int Value { get; set; } }");
      }

      var en = new InMemoryAdditionalText("Fast.en.json", """{"ok":"OK"}""");
      var compilation1 = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(en);
      driver = driver.RunGenerators(compilation1);

      var compilation2 = compilation1.AddSyntaxTrees(
         CSharpSyntaxTree.ParseText(sb.ToString(), CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), path: "ManyPlainTypes.cs"));

      driver = driver.RunGenerators(compilation2);
      var run2 = driver.GetRunResult().Results[0];

      var declOutputs = run2.TrackedSteps[LocalizationGenerator.StepDeclarations].SelectMany(static s => s.Outputs).ToArray();
      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(declOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(compiledOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(sourceOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
   }

   [Test]
   public async Task CompilesLargeMultiLocaleCatalogFastDeterministicallyAndCachesCleanly()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace LargeCatalogDemo;
      [LocalizationCatalog(BaseName = "Large", DefaultLocale = "en", EmitPseudoLocale = true)]
      public partial class LargeCatalog;
      """;

      var enJson = BuildLargeLocaleJson("en", 250);
      var deJson = BuildLargeLocaleJson("de", 250);
      var plJson = BuildLargeLocaleJson("pl", 250);
      var arJson = BuildLargeLocaleJson("ar", 250);
      var jaJson = BuildLargeLocaleJson("ja", 250);

      AdditionalText[] forwardFiles =
      [
         new InMemoryAdditionalText("Locales/Large.en.json", enJson),
         new InMemoryAdditionalText("Locales/Large.de.json", deJson),
         new InMemoryAdditionalText("Locales/Large.pl.json", plJson),
         new InMemoryAdditionalText("Locales/Large.ar.json", arJson),
         new InMemoryAdditionalText("Locales/Large.ja.json", jaJson)
      ];

      AdditionalText[] reversedFiles =
      [
         new InMemoryAdditionalText("Locales/Large.ja.json", jaJson),
         new InMemoryAdditionalText("Locales/Large.ar.json", arJson),
         new InMemoryAdditionalText("Locales/Large.pl.json", plJson),
         new InMemoryAdditionalText("Locales/Large.de.json", deJson),
         new InMemoryAdditionalText("Locales/Large.en.json", enJson)
      ];

      var compilation = GeneratorTestDriver.CreateCompilation(source);
      var driver1 = GeneratorTestDriver.CreateDriver(forwardFiles);
      var sw = Stopwatch.StartNew();
      driver1 = driver1.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);
      sw.Stop();

      var run1 = driver1.GetRunResult().Results[0];
      var compileErrors = outputCompilation.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToArray();

      await Assert.That(genDiagnostics).IsEmpty();
      await Assert.That(compileErrors).IsEmpty();
      await Assert.That(run1.GeneratedSources.Length).IsEqualTo(1);
      await Assert.That(sw.ElapsedMilliseconds).IsLessThan(10_000);

      var driver2 = GeneratorTestDriver.CreateDriver(reversedFiles);
      driver2 = driver2.RunGenerators(compilation);
      var run2 = driver2.GetRunResult().Results[0];

      await Assert.That(run1.GeneratedSources[0].SourceText.ToString()).IsEqualTo(run2.GeneratedSources[0].SourceText.ToString());

      var compilationWithEdit = compilation.AddSyntaxTrees(
         CSharpSyntaxTree.ParseText("namespace LargeCatalogDemo; public sealed class ExtraClass { }", CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), path: "Extra.cs"));

      var cachedSw = Stopwatch.StartNew();
      driver1 = driver1.RunGenerators(compilationWithEdit);
      cachedSw.Stop();

      var runCached = driver1.GetRunResult().Results[0];
      var cachedSourceOutputs = runCached.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(cachedSourceOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(cachedSw.ElapsedMilliseconds).IsLessThan(5_000);
   }

   [Test]
   public async Task ContainsNoForbiddenRoslynTypesAcrossAllFourTrackedPipelineSteps()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace SpecAuditDemo;
      [LocalizationCatalog(BaseName = "Spec", DefaultLocale = "en", EmitPseudoLocale = true)]
      [LocalizationFallback("de-CH", "de")]
      [LocalizationAlias("gsw", "de")]
      public partial class SpecCatalog;
      """;

      var en = new InMemoryAdditionalText("Spec.en.json", """{"a":{"b":"Hello {name}"},"c":"{count, plural, one{# item} other{# items}}"}""");
      var de = new InMemoryAdditionalText("Spec.de.json", """{"a":{"b":"Hallo {name}"},"c":"{count, plural, one{# Artikel} other{# Artikel}}"}""");

      var compilation = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(en, de);
      driver = driver.RunGenerators(compilation);
      var result = driver.GetRunResult().Results[0];

      var violations = new List<string>();
      var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);

      string[] trackedSteps =
      [
         LocalizationGenerator.StepDeclarations,
         LocalizationGenerator.StepParsedFiles,
         LocalizationGenerator.StepMatchedCatalogInputs,
         LocalizationGenerator.StepCompiledCatalogs
      ];

      for (var i = 0; i < trackedSteps.Length; i++)
      {
         var stepName = trackedSteps[i];
         await Assert.That(result.TrackedSteps.ContainsKey(stepName)).IsTrue();

         foreach (var step in result.TrackedSteps[stepName])
         {
            foreach (var output in step.Outputs)
            {
               InspectObject(output.Value, stepName, visited, violations);
            }
         }
      }

      await Assert.That(violations).IsEmpty();
   }

   [Test]
   public async Task KeepsParsedFilesCachedWhenCatalogAttributeChangesAndIsolatesAddedOrRemovedCatalogs()
   {
      var catalogAV1 = """
      using Beskar.Localization.Contracts.Attributes;
      namespace IsoDemo;
      [LocalizationCatalog(BaseName = "Alpha", DefaultLocale = "en", EmitPseudoLocale = false)]
      public partial class AlphaCatalog;
      """;

      var catalogAV2 = """
      using Beskar.Localization.Contracts.Attributes;
      namespace IsoDemo;
      [LocalizationCatalog(BaseName = "Alpha", DefaultLocale = "en", EmitPseudoLocale = true)]
      public partial class AlphaCatalog;
      """;

      var catalogBSource = """
      using Beskar.Localization.Contracts.Attributes;
      namespace IsoDemo;
      [LocalizationCatalog(BaseName = "Beta", DefaultLocale = "en")]
      public partial class BetaCatalog;
      """;

      var alphaEn = new InMemoryAdditionalText("Locales/Alpha.en.json", """{"a":"Alpha EN"}""");
      var alphaDe = new InMemoryAdditionalText("Locales/Alpha.de.json", """{"a":"Alpha DE"}""");
      var betaEn = new InMemoryAdditionalText("Locales/Beta.en.json", """{"b":"Beta EN"}""");
      var betaFr = new InMemoryAdditionalText("Locales/Beta.fr.json", """{"b":"Beta FR"}""");

      var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
      var comp1 = GeneratorTestDriver.CreateCompilation(catalogAV1);
      var driver = GeneratorTestDriver.CreateDriver(alphaEn, alphaDe, betaEn);

      driver = driver.RunGenerators(comp1);
      await Assert.That(driver.GetRunResult().Results[0].GeneratedSources.Length).IsEqualTo(1);

      var comp2 = comp1.ReplaceSyntaxTree(comp1.SyntaxTrees[0], CSharpSyntaxTree.ParseText(catalogAV2, parseOptions, path: "TestCatalog.cs"));
      driver = driver.RunGenerators(comp2);
      var runAttrToggle = driver.GetRunResult().Results[0];

      var parsedOnToggle = runAttrToggle.TrackedSteps[LocalizationGenerator.StepParsedFiles].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(parsedOnToggle.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();

      var comp3 = comp2.AddSyntaxTrees(CSharpSyntaxTree.ParseText(catalogBSource, parseOptions, path: "BetaCatalog.cs"));
      driver = driver.RunGenerators(comp3);
      var runAddCatalogB = driver.GetRunResult().Results[0];

      await Assert.That(runAddCatalogB.GeneratedSources.Length).IsEqualTo(2);
      var compiledOnAddB = runAddCatalogB.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(compiledOnAddB.Count(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsEqualTo(1);
      await Assert.That(compiledOnAddB.Count(static o => o.Reason == IncrementalStepRunReason.New)).IsEqualTo(1);

      driver = driver.AddAdditionalTexts([betaFr]);
      driver = driver.RunGenerators(comp3);
      var runAddBetaFr = driver.GetRunResult().Results[0];

      var compiledOnAddFr = runAddBetaFr.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(compiledOnAddFr.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(1);
      await Assert.That(compiledOnAddFr.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);

      driver = driver.RemoveAdditionalTexts([betaFr]);
      driver = driver.RunGenerators(comp3);
      var runRemoveBetaFr = driver.GetRunResult().Results[0];

      var compiledOnRemoveFr = runRemoveBetaFr.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(compiledOnRemoveFr.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(1);
      await Assert.That(compiledOnRemoveFr.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);
   }

   private static string BuildLargeLocaleJson(string locale, int keyCount)
   {
      var sb = new StringBuilder(keyCount * 96);
      sb.AppendLine("{");

      var groupCount = 10;
      var perGroup = keyCount / groupCount;

      for (var g = 0; g < groupCount; g++)
      {
         sb.Append("  \"group").Append(g.ToString(CultureInfo.InvariantCulture)).AppendLine("\": {");

         for (var k = 0; k < perGroup; k++)
         {
            var comma = k < perGroup - 1 ? "," : string.Empty;
            sb.Append("    \"item").Append(k.ToString(CultureInfo.InvariantCulture)).Append("\": ");

            if (k % 5 == 0)
            {
               sb.Append('"').Append(BuildPluralForLocale(locale, k)).Append('"').AppendLine(comma);
            }
            else if (k % 5 == 1)
            {
               sb.Append("\"[").Append(locale).Append("] Order #{id:int} by {user} total {amount:decimal:N2}\"").AppendLine(comma);
            }
            else if (k % 5 == 2)
            {
               sb.Append("\"{role, select, admin{Admin ").Append(locale).Append("} other{User ").Append(locale).Append("}}\"").AppendLine(comma);
            }
            else
            {
               sb.Append("\"Static message ").Append(locale).Append(' ').Append(g.ToString(CultureInfo.InvariantCulture)).Append('-').Append(k.ToString(CultureInfo.InvariantCulture)).Append('"').AppendLine(comma);
            }
         }

         sb.Append("  }").AppendLine(g < groupCount - 1 ? "," : string.Empty);
      }

      sb.AppendLine("}");
      return sb.ToString();
   }

   private static string BuildPluralForLocale(string locale, int idx)
   {
      var suffix = idx.ToString(CultureInfo.InvariantCulture);

      return locale switch
      {
         "pl" => "{count, plural, one{# element " + suffix + "} few{# elementy " + suffix + "} many{# elementów " + suffix + "} other{# elementu " + suffix + "}}",
         "ar" => "{count, plural, zero{لا " + suffix + "} one{واحد " + suffix + "} two{اثنان " + suffix + "} few{# قليلة " + suffix + "} many{# كثيرة " + suffix + "} other{# أخرى " + suffix + "}}",
         "ja" => "{count, plural, other{# 件 " + suffix + "}}",
         _ => "{count, plural, one{# item " + suffix + "} other{# items " + suffix + "}}"
      };
   }

   private static void InspectObject(object? value, string path, HashSet<object> visited, List<string> violations)
   {
      if (value is null)
      {
         return;
      }

      var type = value.GetType();

      if (type.IsPrimitive || type == typeof(string) || type.IsEnum || type == typeof(decimal))
      {
         return;
      }

      if (typeof(ISymbol).IsAssignableFrom(type)
         || typeof(SyntaxNode).IsAssignableFrom(type)
         || typeof(SemanticModel).IsAssignableFrom(type)
         || typeof(Location).IsAssignableFrom(type)
         || typeof(Compilation).IsAssignableFrom(type))
      {
         violations.Add($"{path}: forbidden Roslyn type {type.FullName}");
         return;
      }

      if (type.IsArray)
      {
         if (!path.EndsWith("._array", StringComparison.Ordinal))
         {
            violations.Add($"{path}: raw array {type.FullName}");
         }

         return;
      }

      if (type.IsGenericType)
      {
         var genericDef = type.GetGenericTypeDefinition();

         if (genericDef == typeof(List<>) || genericDef == typeof(Dictionary<,>) || genericDef == typeof(HashSet<>))
         {
            violations.Add($"{path}: mutable collection {type.FullName}");
            return;
         }
      }

      if (!type.IsValueType && !visited.Add(value))
      {
         return;
      }

      if (type.Name.StartsWith("SequenceArray", StringComparison.Ordinal))
      {
         if (value is IEnumerable enumerable)
         {
            var idx = 0;

            foreach (var item in enumerable)
            {
               InspectObject(item, $"{path}[{idx++}]", visited, violations);
            }
         }

         return;
      }

      var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

      for (var i = 0; i < fields.Length; i++)
      {
         var field = fields[i];
         InspectObject(field.GetValue(value), $"{path}.{field.Name}", visited, violations);
      }
   }
}
