namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Parsed RFC 9110 <c>Accept-Language</c> language range entry with deterministic fixed-point quality weight (<c>0..1000</c>).
/// </summary>
public readonly record struct AcceptedLanguageRange(
   string Tag,
   ushort QualityMilli,
   int OriginalIndex,
   bool IsWildcard)
{
   /// <summary>Gets the floating-point quality weight in the range <c>0.0..1.0</c>.</summary>
   public double Quality => QualityMilli / 1000.0;

   /// <summary>Gets whether this range explicitly excludes the language (<c>q=0</c>).</summary>
   public bool IsExcluded => QualityMilli == 0;
}
