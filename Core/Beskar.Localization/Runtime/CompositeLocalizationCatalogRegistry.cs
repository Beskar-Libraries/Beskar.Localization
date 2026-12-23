using System.Collections.Frozen;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Runtime;

/// <summary>
/// Lock-free <see cref="ILocalizationCatalogRegistry"/> aggregating multiple compiled or runtime catalogs across modular assemblies.
/// </summary>
public sealed class CompositeLocalizationCatalogRegistry : ILocalizationCatalogRegistry
{
   private readonly ILocalizationCatalog[] _catalogs;
   private readonly FrozenDictionary<string, ILocalizationCatalog> _byName;
   private readonly LocaleTag[] _supportedLocales;

   /// <inheritdoc />
   public IReadOnlyList<ILocalizationCatalog> Catalogs => _catalogs;

   /// <inheritdoc />
   public IReadOnlyList<LocaleTag> SupportedLocales => _supportedLocales;

   /// <inheritdoc />
   public LocaleTag DefaultLocale { get; }

   /// <summary>Initializes a composite registry over <paramref name="catalogs"/> with an optional explicit <paramref name="defaultLocale"/>.</summary>
   public CompositeLocalizationCatalogRegistry(
      IEnumerable<ILocalizationCatalog> catalogs,
      LocaleTag defaultLocale = default)
   {
      ArgumentNullException.ThrowIfNull(catalogs);

      var uniqueCatalogs = new List<ILocalizationCatalog>();
      var seenInstances = new HashSet<ILocalizationCatalog>(ReferenceEqualityComparer.Instance);

      foreach (var item in catalogs)
      {
         if (item is not null && seenInstances.Add(item))
         {
            uniqueCatalogs.Add(item);
         }
      }

      _catalogs = [.. uniqueCatalogs];

      var byName = new Dictionary<string, ILocalizationCatalog>(_catalogs.Length, StringComparer.OrdinalIgnoreCase);
      var localeSet = new HashSet<LocaleTag>();
      var localeList = new List<LocaleTag>();

      for (var i = 0; i < _catalogs.Length; i++)
      {
         var catalog = _catalogs[i];
         byName.TryAdd(catalog.CatalogName, catalog);

         var supported = catalog.SupportedLocales;

         for (var j = 0; j < supported.Count; j++)
         {
            if (localeSet.Add(supported[j]))
            {
               localeList.Add(supported[j]);
            }
         }
      }

      _byName = byName.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
      _supportedLocales = [.. localeList];

      if (!defaultLocale.IsEmpty)
      {
         DefaultLocale = defaultLocale;
      }
      else if (_catalogs.Length > 0)
      {
         DefaultLocale = _catalogs[0].DefaultLocale;
      }
      else
      {
         DefaultLocale = LocaleTag.English;
      }
   }

   /// <inheritdoc />
   public bool TryGetCatalog(ReadOnlySpan<char> catalogName, out ILocalizationCatalog? catalog)
      => _byName.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(catalogName, out catalog);

   /// <inheritdoc />
   public bool TryFindCatalogForKey(ReadOnlySpan<char> key, out ILocalizationCatalog? catalog)
   {
      for (var i = 0; i < _catalogs.Length; i++)
      {
         if (_catalogs[i].ContainsKey(key))
         {
            catalog = _catalogs[i];
            return true;
         }
      }

      catalog = null;
      return false;
   }

   /// <inheritdoc />
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<char> acceptLanguageHeader)
      => AcceptLanguageNegotiator.Negotiate(acceptLanguageHeader, _supportedLocales, DefaultLocale);

   /// <inheritdoc />
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<byte> acceptLanguageHeaderUtf8)
      => AcceptLanguageNegotiator.NegotiateUtf8(acceptLanguageHeaderUtf8, _supportedLocales, DefaultLocale);
}
