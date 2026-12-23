using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CompiledCatalogSpec(
   CatalogRenderDeclarationSpec Declaration,
   SequenceArray<CompiledLocaleSpec> Locales,
   int DefaultLocaleIndex,
   SequenceArray<CompiledMessageSpec> Messages,
   SequenceArray<CompiledGroupSpec> RootGroups,
   SequenceArray<int> RootMessageIndices);
