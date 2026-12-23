using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CatalogRenderDeclarationSpec(
   string TypeName,
   string Namespace,
   string Accessibility,
   bool IsReadOnly,
   string TypeKeyword,
   string HintFileName,
   SequenceArray<ContainingTypeSpec> ContainingTypes,
   string BaseName,
   string DefaultLocaleCanonical,
   string DefaultLocaleNormalized,
   SequenceArray<LocaleMappingSpec> Aliases,
   SequenceArray<LocaleMappingSpec> Fallbacks,
   bool EmitNestedGroups,
   bool EmitUtf8Methods,
   bool EmitDynamicLookup);
