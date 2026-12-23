using System.Buffers;
using System.Collections.Immutable;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Formatting;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Beskar.Localization.Generator.Tests;

internal static class GeneratorTestDriver
{
   private static readonly MetadataReference[] BaseReferences = CollectMetadataReferences();

   public static CSharpCompilation CreateCompilation(
      string source,
      NullableContextOptions nullableOptions = NullableContextOptions.Enable,
      DocumentationMode documentationMode = DocumentationMode.None,
      string assemblyName = "GeneratorTestAssembly",
      IEnumerable<MetadataReference>? additionalReferences = null,
      IEnumerable<(string Path, string Source)>? additionalSources = null)
   {
      var parseOptions = CSharpParseOptions.Default
         .WithLanguageVersion(LanguageVersion.Preview)
         .WithDocumentationMode(documentationMode);

      var trees = new List<SyntaxTree>
      {
         CSharpSyntaxTree.ParseText(source, parseOptions, path: "TestCatalog.cs")
      };

      if (additionalSources is not null)
      {
         foreach (var (path, src) in additionalSources)
         {
            trees.Add(CSharpSyntaxTree.ParseText(src, parseOptions, path: path));
         }
      }

      var references = BaseReferences;

      if (additionalReferences is not null)
      {
         references = [.. references, .. additionalReferences];
      }

      var options = new CSharpCompilationOptions(
         OutputKind.DynamicallyLinkedLibrary,
         nullableContextOptions: nullableOptions);

      return CSharpCompilation.Create(assemblyName, trees, references, options);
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

   public static (byte[] AssemblyBytes, MetadataReference Reference, GeneratorDriverRunResult RunResult, ImmutableArray<Diagnostic> Diagnostics) CompileAndEmit(
      string assemblyName,
      string source,
      AdditionalText[] additionalTexts,
      IEnumerable<MetadataReference>? additionalReferences = null,
      IEnumerable<(string Path, string Source)>? additionalSources = null)
   {
      var compilation = CreateCompilation(
         source,
         assemblyName: assemblyName,
         additionalReferences: additionalReferences,
         additionalSources: additionalSources);

      var driver = CreateDriver(additionalTexts);
      driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out var outputCompilation, out var genDiagnostics);

      using var peStream = new MemoryStream();
      var emitResult = outputCompilation.Emit(peStream);
      var allDiagnostics = genDiagnostics.AddRange(emitResult.Diagnostics);
      var bytes = emitResult.Success ? peStream.ToArray() : [];
      var reference = emitResult.Success ? MetadataReference.CreateFromImage(bytes) : MetadataReference.CreateFromImage([]);
      return (bytes, reference, driver.GetRunResult(), allDiagnostics);
   }

   public static AssemblyLoadContext CreateIsolatedLoadContext(params byte[][] assemblyImages)
   {
      var context = new AssemblyLoadContext("GeneratorTestIsolatedContext", isCollectible: true);

      for (var i = 0; i < assemblyImages.Length; i++)
      {
         using var stream = new MemoryStream(assemblyImages[i]);
         context.LoadFromStream(stream);
      }

      return context;
   }

   public static Assembly LoadSingleAssembly(byte[] assemblyImage, out AssemblyLoadContext context)
   {
      context = new AssemblyLoadContext("GeneratorTestSingleContext", isCollectible: true);
      using var stream = new MemoryStream(assemblyImage);
      return context.LoadFromStream(stream);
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
