using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Aggregates one or more compiled <see cref="ILocalizationCatalog"/> instances across modular application assemblies.
/// </summary>
public interface ILocalizationCatalogRegistry
{
   /// <summary>Gets all registered catalogs in deterministic lookup order.</summary>
   public IReadOnlyList<ILocalizationCatalog> Catalogs { get; }

   /// <summary>Gets the union of supported locales across all registered catalogs.</summary>
   public IReadOnlyList<LocaleTag> SupportedLocales { get; }

   /// <summary>Gets the primary default locale for the application.</summary>
   public LocaleTag DefaultLocale { get; }

   /// <summary>Attempts to retrieve a registered catalog by <paramref name="catalogName"/>.</summary>
   public bool TryGetCatalog(ReadOnlySpan<char> catalogName, out ILocalizationCatalog? catalog);

   /// <summary>Attempts to find the first registered catalog containing <paramref name="key"/>.</summary>
   public bool TryFindCatalogForKey(ReadOnlySpan<char> key, out ILocalizationCatalog? catalog);

   /// <summary>Negotiates the best supported locale across all registered catalogs from an <c>Accept-Language</c> span.</summary>
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<char> acceptLanguageHeader);

   /// <summary>Negotiates the best supported locale across all registered catalogs from an <c>Accept-Language</c> UTF-8 byte span.</summary>
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<byte> acceptLanguageHeaderUtf8);
}
