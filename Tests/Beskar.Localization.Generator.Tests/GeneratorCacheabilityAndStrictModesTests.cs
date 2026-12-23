using System.Collections;
using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorCacheabilityAndStrictModesTests
{
   [Test]
   public async Task HitsIncrementalCacheOnUnrelatedCodeEditAndSingleLocaleFileEdit()
   {
      var catalogSource = """
      using Beskar.Localization.Contracts.Attributes;

      namespace Demo;

      [LocalizationCatalog(BaseName = "App", DefaultLocale = "en")]
      public partial class AppCatalog;
      """;

      var unrelatedV1 = """
      namespace Demo;
      public sealed class UnrelatedService { public int Value => 1; }
      """;

      var unrelatedV2 = """
      namespace Demo;
      [System.Obsolete("v2")]
      public sealed class UnrelatedService { public int Value => 2; }
      public sealed class AnotherPlainType { public string Label => "x"; }
      """;

      var enText = new InMemoryAdditionalText("App.en.json", """{"hello":"Hello {name}!","items":"{count, plural, one{# item} other{# items}}"}""");
      var deTextV1 = new InMemoryAdditionalText("App.de.json", """{"hello":"Hallo {name}!","items":"{count, plural, one{# Artikel} other{# Artikel}}"}""");
      var deTextV2 = new InMemoryAdditionalText("App.de.json", """{"hello":"Servus {name}!","items":"{count, plural, one{# Artikel} other{# Artikel}}"}""");

      var compilation1 = GeneratorTestDriver.CreateCompilation(catalogSource)
         .AddSyntaxTrees(CSharpSyntaxTree.ParseText(unrelatedV1, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), path: "Unrelated.cs"));

      var driver = GeneratorTestDriver.CreateDriver(enText, deTextV1);
      driver = driver.RunGenerators(compilation1);
      var run1 = driver.GetRunResult().Results[0];

      await Assert.That(run1.Diagnostics.IsEmpty).IsTrue();
      await Assert.That(run1.GeneratedSources.Length).IsEqualTo(1);

      var compilation2 = compilation1.ReplaceSyntaxTree(
         compilation1.SyntaxTrees[1],
         CSharpSyntaxTree.ParseText(unrelatedV2, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview), path: "Unrelated.cs"));

      driver = driver.RunGenerators(compilation2);
      var run2 = driver.GetRunResult().Results[0];

      var declStep2 = run2.TrackedSteps[LocalizationGenerator.StepDeclarations];
      var filesStep2 = run2.TrackedSteps[LocalizationGenerator.StepParsedFiles];
      var compiledStep2 = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs];
      var outputSteps2 = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(declStep2.SelectMany(static s => s.Outputs).All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(filesStep2.SelectMany(static s => s.Outputs).All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(compiledStep2.SelectMany(static s => s.Outputs).All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(outputSteps2.Length).IsGreaterThan(0);
      await Assert.That(outputSteps2.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();

      driver = driver.ReplaceAdditionalText(deTextV1, deTextV2);
      driver = driver.RunGenerators(compilation2);
      var run3 = driver.GetRunResult().Results[0];

      var filesOutputs3 = run3.TrackedSteps[LocalizationGenerator.StepParsedFiles].SelectMany(static s => s.Outputs).ToArray();
      var cachedFileCount = filesOutputs3.Count(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged);
      var modifiedFileCount = filesOutputs3.Count(static o => o.Reason == IncrementalStepRunReason.Modified);

      await Assert.That(cachedFileCount).IsEqualTo(1);
      await Assert.That(modifiedFileCount).IsEqualTo(1);
   }

   [Test]
   public async Task ContainsNoForbiddenRoslynTypesOrReferenceArraysInPipelineSpecs()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace Demo;
      [LocalizationCatalog(BaseName = "App", DefaultLocale = "en")]
      public partial class AppCatalog;
      """;

      var en = new InMemoryAdditionalText("App.en.json", """{"a":"Hello {name}","b":"{count, plural, one{# item} other{# items}}"}""");
      var de = new InMemoryAdditionalText("App.de.json", """{"a":"Hallo {name}","b":"{count, plural, one{# Artikel} other{# Artikel}}"}""");

      var compilation = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(en, de);
      driver = driver.RunGenerators(compilation);
      var result = driver.GetRunResult().Results[0];

      var violations = new List<string>();
      var visited = new HashSet<object>(ReferenceEqualityComparer.Instance);

      string[] customStepNames =
      [
         LocalizationGenerator.StepDeclarations,
         LocalizationGenerator.StepParsedFiles,
         LocalizationGenerator.StepCompiledCatalogs
      ];

      for (var i = 0; i < customStepNames.Length; i++)
      {
         var stepName = customStepNames[i];
         await Assert.That(result.TrackedSteps.ContainsKey(stepName)).IsTrue();

         foreach (var entry in result.TrackedSteps[stepName])
         {
            foreach (var output in entry.Outputs)
            {
               InspectPipelineObject(output.Value, stepName, visited, violations);
            }
         }
      }

      await Assert.That(violations).IsEmpty();
   }

   [Test]
   public async Task CompilesCleanlyUnderStrictCompilerModesForClassStructAndNestedTypes()
   {
      var source = """
      namespace StrictDemo
      {
         public partial class OuterHost
         {
            [global::Beskar.Localization.Contracts.Attributes.LocalizationCatalog(BaseName = "StrictApp", DefaultLocale = "en", EmitPseudoLocale = true)]
            public partial class NestedCatalog;
         }

         [global::Beskar.Localization.Contracts.Attributes.LocalizationCatalog(BaseName = "StrictApp", DefaultLocale = "en")]
         public partial struct StructCatalog;
      }
      """;

      var en = new InMemoryAdditionalText("StrictApp.en.json", """{"auth":{"login":"Sign in {user}","count":"{n, plural, =0{None} one{# item} other{# items}}"}}""");
      var de = new InMemoryAdditionalText("StrictApp.de.json", """{"auth":{"login":"Anmelden {user}","count":"{n, plural, =0{Keine} one{# Element} other{# Elemente}}"}}""");

      var compilation = GeneratorTestDriver.CreateCompilation(
         source,
         nullableOptions: NullableContextOptions.Disable,
         documentationMode: DocumentationMode.Diagnose);

      var driver = GeneratorTestDriver.CreateDriver(en, de);
      driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);

      var errorsOrWarnings = genDiagnostics
         .Concat(outputCompilation.GetDiagnostics())
         .Where(static d => d.Severity == DiagnosticSeverity.Error
            || (d.Severity >= DiagnosticSeverity.Warning
               && (d.Location.SourceTree is null || !d.Location.SourceTree.FilePath.Equals("TestCatalog.cs", StringComparison.Ordinal) || d.Id != "CS1591")))
         .ToArray();

      await Assert.That(errorsOrWarnings).IsEmpty();
   }

   private static void InspectPipelineObject(object? value, string path, HashSet<object> visited, List<string> violations)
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
            violations.Add($"{path}: raw reference-compared array {type.FullName}");
         }

         return;
      }

      if (type.IsGenericType)
      {
         var genericDef = type.GetGenericTypeDefinition();

         if (genericDef == typeof(List<>) || genericDef == typeof(Dictionary<,>) || genericDef == typeof(HashSet<>))
         {
            violations.Add($"{path}: mutable reference-compared collection {type.FullName}");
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
               InspectPipelineObject(item, $"{path}[{idx++}]", visited, violations);
            }
         }

         return;
      }

      var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

      for (var i = 0; i < fields.Length; i++)
      {
         var field = fields[i];
         InspectPipelineObject(field.GetValue(value), $"{path}.{field.Name}", visited, violations);
      }
   }
}
