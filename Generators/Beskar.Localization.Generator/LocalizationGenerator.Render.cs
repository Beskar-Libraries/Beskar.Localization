using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Models;
using Beskar.Localization.Generator.Rendering;
using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator;

public sealed partial class LocalizationGenerator
{
   private static void RenderCatalog(SourceProductionContext context, MaybeSpec<CompiledCatalogSpec> compiled)
   {
      context.DispatchDiagnostics(DiagnosticDescriptors, compiled.Diagnostics);

      if (!compiled.HasValue)
      {
         return;
      }

      var renderer = new CatalogRenderer(context, compiled.Value);
      renderer.Render(compiled.Value.Declaration.HintFileName);
   }
}
