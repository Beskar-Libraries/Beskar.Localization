using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CatalogDeclarationSpec(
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
   byte Format,
   SequenceArray<string> RequiredLocales,
   SequenceArray<LocaleMappingSpec> Aliases,
   SequenceArray<LocaleMappingSpec> Fallbacks,
   bool EmitNestedGroups,
   bool EmitUtf8Methods,
   bool EmitDynamicLookup,
   bool EmitPseudoLocale,
   byte MissingKeySeverity,
   byte ExtraKeySeverity,
   byte MissingPluralCategorySeverity,
   byte FuzzyOrEmptySeverity,
   LocationSpec? DeclarationLocation);
