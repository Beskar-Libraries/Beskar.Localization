using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beskar.Localization.Generator.Tests;

public sealed class GeneratorCachingAndMultiProjectExhaustiveTests
{
   [Test]
   public async Task KeepsParsedFilesAndCompiledOutputCachedWhenEditingUnrelatedMethodInSameCatalogFile()
   {
      var sourceV1 = """
      using Beskar.Localization.Contracts.Attributes;
      namespace SameFileDemo;
      [LocalizationCatalog(BaseName = "App", DefaultLocale = "en")]
      public partial class AppCatalog
      {
         public static int Helper() => 1;
      }
      """;

      var sourceV2 = """
      using Beskar.Localization.Contracts.Attributes;
      namespace SameFileDemo;
      [LocalizationCatalog(BaseName = "App", DefaultLocale = "en")]
      public partial class AppCatalog
      {
         public static int Helper() => 42;
      }
      """;

      var en = new InMemoryAdditionalText("App.en.json", "{\"ok\":\"OK\"}");
      var parseOptions = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
      var comp1 = GeneratorTestDriver.CreateCompilation(sourceV1);
      var driver = GeneratorTestDriver.CreateDriver(en);

      driver = driver.RunGenerators(comp1);
      var comp2 = comp1.ReplaceSyntaxTree(comp1.SyntaxTrees[0], CSharpSyntaxTree.ParseText(sourceV2, parseOptions, path: "TestCatalog.cs"));
      driver = driver.RunGenerators(comp2);

      var run2 = driver.GetRunResult().Results[0];
      var parsedOutputs = run2.TrackedSteps[LocalizationGenerator.StepParsedFiles].SelectMany(static s => s.Outputs).ToArray();
      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(parsedOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(compiledOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(sourceOutputs.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();
   }

   [Test]
   public async Task KeepsOutputCachedWhenOnlyCommentsOrWhitespaceChangeInJsonAndPoFiles()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace CommentShiftDemo;
      [LocalizationCatalog(BaseName = "JsonCat", DefaultLocale = "en")]
      public partial class JsonCat;
      [LocalizationCatalog(BaseName = "PoCat", DefaultLocale = "en")]
      public partial class PoCat;
      """;

      var jsonV1 = new InMemoryAdditionalText("JsonCat.en.json", "{\"a\":\"Hello\"}");
      var jsonV2 = new InMemoryAdditionalText("JsonCat.en.json", "{\n  // updated comment\n  \"a\":   \"Hello\"\n}\n");
      var poV1 = new InMemoryAdditionalText("PoCat.en.po", "msgid \"a\"\nmsgstr \"Hello\"\n");
      var poV2 = new InMemoryAdditionalText("PoCat.en.po", "# translator note\n\nmsgid \"a\"\nmsgstr \"Hello\"\n");

      var comp = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(jsonV1, poV1);
      driver = driver.RunGenerators(comp);

      driver = driver.ReplaceAdditionalText(jsonV1, jsonV2).ReplaceAdditionalText(poV1, poV2);
      driver = driver.RunGenerators(comp);

      var run2 = driver.GetRunResult().Results[0];
      var compiledOutputs = run2.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = run2.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(compiledOutputs.All(static o => o.Reason is IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged)).IsTrue();
      await Assert.That(sourceOutputs.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();
   }

   [Test]
   public async Task IsolatesFourCatalogsWhenSingleFileInThirdCatalogOrUnrelatedNonCatalogFileChanges()
   {
      var source = """
      using Beskar.Localization.Contracts.Attributes;
      namespace FourCatalogsDemo;
      [LocalizationCatalog(BaseName = "Cat1", DefaultLocale = "en")]
      public partial class Cat1;
      [LocalizationCatalog(BaseName = "Cat2", DefaultLocale = "en")]
      public partial class Cat2;
      [LocalizationCatalog(BaseName = "Cat3", DefaultLocale = "en")]
      public partial class Cat3;
      [LocalizationCatalog(BaseName = "Cat4", DefaultLocale = "en")]
      public partial class Cat4;
      """;

      var f1 = new InMemoryAdditionalText("Cat1.en.json", "{\"k\":\"1\"}");
      var f2 = new InMemoryAdditionalText("Cat2.en.json", "{\"k\":\"2\"}");
      var f3V1 = new InMemoryAdditionalText("Cat3.en.json", "{\"k\":\"3\"}");
      var f3V2 = new InMemoryAdditionalText("Cat3.en.json", "{\"k\":\"3-updated\"}");
      var f4 = new InMemoryAdditionalText("Cat4.en.json", "{\"k\":\"4\"}");
      var unrelatedTxt = new InMemoryAdditionalText("README.txt", "hello");

      var comp = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(f1, f2, f3V1, f4);
      driver = driver.RunGenerators(comp);

      driver = driver.AddAdditionalTexts([unrelatedTxt]);
      driver = driver.RunGenerators(comp);
      var runAfterTxt = driver.GetRunResult().Results[0];
      var outputsAfterTxt = runAfterTxt.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();
      await Assert.That(outputsAfterTxt.All(static o => o.Reason == IncrementalStepRunReason.Cached)).IsTrue();

      driver = driver.ReplaceAdditionalText(f3V1, f3V2);
      driver = driver.RunGenerators(comp);
      var runAfterCat3 = driver.GetRunResult().Results[0];

      var compiledOutputs = runAfterCat3.TrackedSteps[LocalizationGenerator.StepCompiledCatalogs].SelectMany(static s => s.Outputs).ToArray();
      var sourceOutputs = runAfterCat3.TrackedOutputSteps.Values.SelectMany(static steps => steps).SelectMany(static s => s.Outputs).ToArray();

      await Assert.That(compiledOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(3);
      await Assert.That(compiledOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);
      await Assert.That(sourceOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Cached)).IsEqualTo(3);
      await Assert.That(sourceOutputs.Count(static o => o.Reason == IncrementalStepRunReason.Modified)).IsEqualTo(1);
   }

   [Test]
   public async Task ProducesByteIdenticalSourcesRegardlessOfAdditionalFilesOrSyntaxTreeOrder()
   {
      var sourceA = "using Beskar.Localization.Contracts.Attributes;\nnamespace OrderDemo;\n[LocalizationCatalog(BaseName = \"Alpha\", DefaultLocale = \"en\")]\npublic partial class AlphaCat;";
      var sourceB = "using Beskar.Localization.Contracts.Attributes;\nnamespace OrderDemo;\n[LocalizationCatalog(BaseName = \"Beta\", DefaultLocale = \"en\")]\npublic partial class BetaCat;";

      AdditionalText[] filesA =
      [
         new InMemoryAdditionalText("Alpha.en.json", "{\"b\":\"B\",\"a\":\"A\"}"),
         new InMemoryAdditionalText("Alpha.de.json", "{\"a\":\"A-de\",\"b\":\"B-de\"}"),
         new InMemoryAdditionalText("Beta.en.json", "{\"x\":\"X\"}"),
         new InMemoryAdditionalText("Beta.fr.json", "{\"x\":\"X-fr\"}")
      ];

      AdditionalText[] filesB = [filesA[3], filesA[1], filesA[2], filesA[0]];

      var comp1 = GeneratorTestDriver.CreateCompilation(sourceA, additionalSources: [("Beta.cs", sourceB)]);
      var comp2 = GeneratorTestDriver.CreateCompilation(sourceB, additionalSources: [("Alpha.cs", sourceA)]);

      var d1 = GeneratorTestDriver.CreateDriver(filesA).RunGenerators(comp1).GetRunResult().Results[0];
      var d2 = GeneratorTestDriver.CreateDriver(filesB).RunGenerators(comp2).GetRunResult().Results[0];

      var map1 = d1.GeneratedSources.ToDictionary(static s => s.HintName, static s => s.SourceText.ToString(), StringComparer.Ordinal);
      var map2 = d2.GeneratedSources.ToDictionary(static s => s.HintName, static s => s.SourceText.ToString(), StringComparer.Ordinal);

      await Assert.That(map1.Count).IsEqualTo(2);
      await Assert.That(map1["OrderDemo.AlphaCat.Localization.g.cs"]).IsEqualTo(map2["OrderDemo.AlphaCat.Localization.g.cs"]);
      await Assert.That(map1["OrderDemo.BetaCat.Localization.g.cs"]).IsEqualTo(map2["OrderDemo.BetaCat.Localization.g.cs"]);
   }

   [Test]
   public async Task HonorsPreCanceledCancellationTokenDuringGeneratorExecution()
   {
      var source = "using Beskar.Localization.Contracts.Attributes;\nnamespace CancelDemo;\n[LocalizationCatalog(BaseName = \"Cat\", DefaultLocale = \"en\")]\npublic partial class Cat;";
      var comp = GeneratorTestDriver.CreateCompilation(source);
      var driver = GeneratorTestDriver.CreateDriver(new InMemoryAdditionalText("Cat.en.json", "{\"a\":\"1\"}"));
      using var cts = new CancellationTokenSource();
      cts.Cancel();

      await Assert.That(() => driver.RunGenerators(comp, cts.Token)).Throws<OperationCanceledException>();
   }

   [Test]
   public async Task CompilesAndExecutesDiamondFourProjectDependencyGraphWithSharedBaseNamesAndInternalStructs()
   {
      var baseSrc = """
      using System.Runtime.CompilerServices;
      using Beskar.Localization.Contracts.Attributes;
      [assembly: InternalsVisibleTo("DiamondApp")]
      namespace DiamondBase;
      [LocalizationCatalog(BaseName = "Messages", DefaultLocale = "en")]
      public partial class BaseMessages;
      [LocalizationCatalog(BaseName = "InternalStruct", DefaultLocale = "en")]
      internal readonly partial struct BaseInternalStructCatalog;
      """;

      var leftSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace DiamondLeft;
      [LocalizationCatalog(BaseName = "Messages", DefaultLocale = "en")]
      public partial class LeftMessages;
      """;

      var rightSrc = """
      using Beskar.Localization.Contracts.Attributes;
      namespace DiamondRight;
      [LocalizationCatalog(BaseName = "Messages", DefaultLocale = "en")]
      public partial class RightMessages;
      """;

      var appSrc = """
      using Beskar.Localization.Runtime;
      using DiamondBase;
      using DiamondLeft;
      using DiamondRight;
      namespace DiamondApp;
      public static class DiamondProbe
      {
         public static string Run()
         {
            var registry = new CompositeLocalizationCatalogRegistry(
            [
               BaseMessages.Instance,
               BaseInternalStructCatalog.Instance,
               LeftMessages.Instance,
               RightMessages.Instance
            ]);
            var formatter = new DefaultLocalizationFormatter(registry);
            return string.Join("|",
            [
               formatter.Format("de", "base.k"),
               formatter.Format("de", "internal.k"),
               formatter.Format("de", "left.k"),
               formatter.Format("de", "right.k"),
               registry.Catalogs.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            ]);
         }
      }
      """;

      var baseProj = GeneratorTestDriver.CompileAndEmit(
         "DiamondBase",
         baseSrc,
         [
            new InMemoryAdditionalText("Messages.en.json", "{\"base\":{\"k\":\"BaseEN\"}}"),
            new InMemoryAdditionalText("Messages.de.json", "{\"base\":{\"k\":\"BaseDE\"}}"),
            new InMemoryAdditionalText("InternalStruct.en.json", "{\"internal\":{\"k\":\"IntEN\"}}"),
            new InMemoryAdditionalText("InternalStruct.de.json", "{\"internal\":{\"k\":\"IntDE\"}}")
         ]);

      var leftProj = GeneratorTestDriver.CompileAndEmit(
         "DiamondLeft",
         leftSrc,
         [
            new InMemoryAdditionalText("Messages.en.json", "{\"left\":{\"k\":\"LeftEN\"}}"),
            new InMemoryAdditionalText("Messages.de.json", "{\"left\":{\"k\":\"LeftDE\"}}")
         ],
         additionalReferences: [baseProj.Reference]);

      var rightProj = GeneratorTestDriver.CompileAndEmit(
         "DiamondRight",
         rightSrc,
         [
            new InMemoryAdditionalText("Messages.en.json", "{\"right\":{\"k\":\"RightEN\"}}"),
            new InMemoryAdditionalText("Messages.de.json", "{\"right\":{\"k\":\"RightDE\"}}")
         ],
         additionalReferences: [baseProj.Reference]);

      var appProj = GeneratorTestDriver.CompileAndEmit(
         "DiamondApp",
         appSrc,
         [],
         additionalReferences: [baseProj.Reference, leftProj.Reference, rightProj.Reference]);

      await Assert.That(baseProj.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(leftProj.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(rightProj.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
      await Assert.That(appProj.Diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();

      var loadCtx = GeneratorTestDriver.CreateIsolatedLoadContext(
         baseProj.AssemblyBytes,
         leftProj.AssemblyBytes,
         rightProj.AssemblyBytes,
         appProj.AssemblyBytes);

      try
      {
         var appAsm = loadCtx.Assemblies.Single(static a => a.GetName().Name == "DiamondApp");
         var result = (string)appAsm.GetType("DiamondApp.DiamondProbe")!.GetMethod("Run")!.Invoke(null, null)!;
         await Assert.That(result).IsEqualTo("BaseDE|IntDE|LeftDE|RightDE|4");
      }
      finally
      {
         loadCtx.Unload();
      }
   }
}
