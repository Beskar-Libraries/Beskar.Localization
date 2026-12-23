using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Strategy used to resolve a requested BCP-47 locale against supported catalog locales.
/// </summary>
[FastEnum]
public enum LocaleFallbackStrategy : byte
{
   /// <summary>Match exact tag, custom fallback chain, BCP-47 parent subtags, and finally the catalog default locale.</summary>
   Bcp47SubtagAndDefault = 0,

   /// <summary>Match only the exact locale (or alias), falling back directly to the default locale.</summary>
   ExactOrDefault = 1,

   /// <summary>Match exact tag, custom fallback chain, and BCP-47 parents without falling back to the default locale.</summary>
   ParentOnly = 2,

   /// <summary>Require an exact match with no parent or default fallback.</summary>
   Strict = 3
}
