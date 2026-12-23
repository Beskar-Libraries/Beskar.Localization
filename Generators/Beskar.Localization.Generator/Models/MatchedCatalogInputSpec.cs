using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct MatchedCatalogInputSpec(
   CatalogDeclarationSpec Declaration,
   SequenceArray<ParsedCatalogFileSpec> MatchedFiles);
