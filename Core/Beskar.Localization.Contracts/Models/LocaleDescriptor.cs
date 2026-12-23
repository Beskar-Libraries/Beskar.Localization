using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Metadata describing a single compiled locale inside an <c>ILocalizationCatalog</c>.
/// </summary>
public readonly record struct LocaleDescriptor(
   LocaleTag Tag,
   TextDirection Direction,
   bool IsDefault,
   int TotalKeys,
   int TranslatedKeys,
   IReadOnlyList<LocaleTag> FallbackChain)
{
   /// <summary>Gets the translation completion ratio in percent (<c>0.0..100.0</c>).</summary>
   public double CoveragePercent => TotalKeys == 0 ? 100.0 : (double)TranslatedKeys * 100.0 / TotalKeys;
}
