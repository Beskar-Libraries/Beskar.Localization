using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Behavior applied by runtime string lookup APIs when a key cannot be resolved.
/// </summary>
[FastEnum]
public enum MissingKeyBehavior : byte
{
   /// <summary>Fall back to the default locale value and return the key if still absent.</summary>
   FallbackToDefault = 0,

   /// <summary>Return the requested key verbatim.</summary>
   ReturnKey = 1,

   /// <summary>Return the requested key wrapped in brackets (for example, <c>[auth.missing]</c>).</summary>
   ReturnBracketedKey = 2,

   /// <summary>Throw <see cref="KeyNotFoundException"/> when a key cannot be resolved.</summary>
   Throw = 3
}
