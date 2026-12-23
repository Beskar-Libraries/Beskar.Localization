using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CompiledLocaleSpec(
   int Index,
   string CanonicalTag,
   string NormalizedTag,
   string EnumMemberName,
   bool IsDefault,
   bool IsRightToLeft,
   bool IsPseudo,
   int TranslatedKeyCount,
   SequenceArray<string> MissingKeys,
   SequenceArray<string> FallbackChain);
