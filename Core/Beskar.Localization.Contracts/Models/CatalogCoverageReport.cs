namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Translation completeness report across all locales compiled into an <c>ILocalizationCatalog</c>.
/// </summary>
public sealed record CatalogCoverageReport(
   string CatalogName,
   LocaleTag DefaultLocale,
   int TotalKeys,
   IReadOnlyList<LocaleDescriptor> Locales,
   IReadOnlyDictionary<LocaleTag, IReadOnlyList<string>> MissingKeysByLocale)
{
   /// <summary>Gets whether every supported locale translates all keys declared in <see cref="DefaultLocale"/>.</summary>
   public bool IsComplete => MissingKeysByLocale.Count == 0;
}
