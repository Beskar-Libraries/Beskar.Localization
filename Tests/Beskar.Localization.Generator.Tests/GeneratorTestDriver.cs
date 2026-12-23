using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Formatting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beskar.Localization.Generator.Tests;

internal static class GeneratorTestDriver
{
   public static CSharpCompilation CreateCompilation(
      string source,
      NullableContextOptions nullableOptions = NullableContextOptions.Enable,
      DocumentationMode documentationMode = DocumentationMode.None)
   {
      var parseOptions = CSharpParseOptions.Default
         .WithLanguageVersion(LanguageVersion.Preview)
         .WithDocumentationMode(documentationMode);

      var tree = CSharpSyntaxTree.ParseText(source, parseOptions, path: "TestCatalog.cs");
      var references = CollectMetadataReferences();

      var options = new CSharpCompilationOptions(
         OutputKind.DynamicallyLinkedLibrary,
         nullableContextOptions: nullableOptions);

      return CSharpCompilation.Create("GeneratorTestAssembly", [tree], references, options);
   }

   public static GeneratorDriver CreateDriver(params AdditionalText[] additionalTexts)
   {
      var generator = new LocalizationGenerator().AsSourceGenerator();
      var driverOptions = new GeneratorDriverOptions(
         IncrementalGeneratorOutputKind.None,
         trackIncrementalGeneratorSteps: true);

      return CSharpGeneratorDriver.Create(
         generators: [generator],
         additionalTexts: ImmutableArray.Create(additionalTexts),
         parseOptions: CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview),
         driverOptions: driverOptions);
   }

   public static (GeneratorDriverRunResult RunResult, Compilation OutputCompilation, ImmutableArray<Diagnostic> AllDiagnostics) Run(
      string source,
      params AdditionalText[] additionalTexts)
   {
      var compilation = CreateCompilation(source);
      var driver = CreateDriver(additionalTexts);
      driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);
      var compileDiagnostics = outputCompilation.GetDiagnostics();
      return (driver.GetRunResult(), outputCompilation, genDiagnostics.AddRange(compileDiagnostics));
   }

   private static MetadataReference[] CollectMetadataReferences()
   {
      var assemblyPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
      var trustedAssemblies = AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;

      if (!string.IsNullOrEmpty(trustedAssemblies))
      {
         foreach (var path in trustedAssemblies.Split(Path.PathSeparator))
         {
            if (!string.IsNullOrWhiteSpace(path)
               && File.Exists(path)
               && !Path.GetFileName(path).Equals("Beskar.Localization.Generator.dll", StringComparison.OrdinalIgnoreCase))
            {
               assemblyPaths.Add(path);
            }
         }
      }

      assemblyPaths.Add(typeof(object).Assembly.Location);
      assemblyPaths.Add(typeof(IBufferWriter<>).Assembly.Location);
      assemblyPaths.Add(typeof(CultureInfo).Assembly.Location);
      assemblyPaths.Add(typeof(LocalizationCatalogAttribute).Assembly.Location);
      assemblyPaths.Add(typeof(LocalizationBufferWriter).Assembly.Location);

      return assemblyPaths.Select(static p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToArray();
   }
}
