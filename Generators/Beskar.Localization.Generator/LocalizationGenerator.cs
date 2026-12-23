using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Beskar.Localization.Generator;

[Generator(LanguageNames.CSharp)]
public sealed partial class LocalizationGenerator : IIncrementalGenerator
{
   internal const string GeneratorName = "Beskar.Localization.Generator";
   internal const string GeneratorVersion = "11.0.0";

   internal const string StepDeclarations = "CatalogDeclarations";
   internal const string StepParsedFiles = "ParsedCatalogFiles";
   internal const string StepMatchedCatalogInputs = "MatchedCatalogInputs";
   internal const string StepCompiledCatalogs = "CompiledCatalogs";

   public void Initialize(IncrementalGeneratorInitializationContext context)
   {
      var declarations = context.SyntaxProvider
         .ForAttributeWithMetadataName(
            CatalogAttributeMetadataName,
            predicate: static (node, _) => IsCandidateTypeDeclaration(node),
            transform: static (ctx, ct) => TransformCatalogDeclaration(ctx, ct))
         .Where(static item => item.HasValue || item.Diagnostics.Length > 0)
         .WithTrackingName(StepDeclarations);

      var parsedFiles = context.AdditionalTextsProvider
         .Where(static file => IsCatalogAdditionalFile(file.Path))
         .Select(static (file, ct) => ParseCatalogFile(file, ct))
         .WithTrackingName(StepParsedFiles);

      var matchedInputs = declarations
         .Combine(parsedFiles.Collect())
         .Select(static (pair, ct) => MatchCatalogFiles(pair.Left, pair.Right, ct))
         .WithTrackingName(StepMatchedCatalogInputs);

      var compiledCatalogs = matchedInputs
         .Select(static (matched, ct) => CompileCatalog(matched, ct))
         .WithTrackingName(StepCompiledCatalogs);

      context.RegisterSourceOutput(
         compiledCatalogs,
         static (spc, compiled) => RenderCatalog(spc, compiled));
   }

   private static bool IsCandidateTypeDeclaration(SyntaxNode node)
      => node is TypeDeclarationSyntax
      {
         RawKind: (int)SyntaxKind.ClassDeclaration
            or (int)SyntaxKind.StructDeclaration
            or (int)SyntaxKind.RecordDeclaration
            or (int)SyntaxKind.RecordStructDeclaration
      };

   private static bool IsCatalogAdditionalFile(string path)
      => path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
         || path.EndsWith(".po", StringComparison.OrdinalIgnoreCase);
}
