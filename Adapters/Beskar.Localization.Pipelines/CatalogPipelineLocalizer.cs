using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Formatting;
using Beskar.Pipelines.Contracts.Interfaces;
using Beskar.Pipelines.Localization;

namespace Beskar.Localization.Pipelines;

/// <summary>
/// <see cref="IPipelineLocalizer"/> implementation backed by compiled <see cref="ILocalizationCatalog"/>s and runtime overrides,
/// falling back cleanly to an optional <see cref="IPipelineLocalizer"/> (by default <see cref="DictionaryPipelineLocalizer"/>)
/// for standard pipeline stages.
/// </summary>
public sealed class CatalogPipelineLocalizer : IPipelineLocalizer
{
   private readonly ILocalizationFormatter _formatter;
   private readonly IPipelineLocalizer? _fallback;

   /// <summary>Initializes a new <see cref="CatalogPipelineLocalizer"/> with the built-in <see cref="DictionaryPipelineLocalizer"/> fallback.</summary>
   public CatalogPipelineLocalizer(
      ILocalizationFormatter formatter,
      ILocalizationCatalogRegistry registry)
      : this(formatter, registry, CreateDefaultFallback(registry))
   {
   }

   /// <summary>Initializes a new <see cref="CatalogPipelineLocalizer"/> with an explicit optional <paramref name="fallback"/>.</summary>
   public CatalogPipelineLocalizer(
      ILocalizationFormatter formatter,
      ILocalizationCatalogRegistry registry,
      IPipelineLocalizer? fallback)
   {
      ArgumentNullException.ThrowIfNull(formatter);
      ArgumentNullException.ThrowIfNull(registry);

      _formatter = formatter;
      _fallback = fallback;
   }

   /// <inheritdoc />
   public string GetString(string language, string key)
   {
      if (string.IsNullOrEmpty(key))
      {
         return string.Empty;
      }

      var localeSpan = language is null ? [] : language.AsSpan();
      var keySpan = key.AsSpan();

      if (_fallback is null)
      {
         return _formatter.Format(localeSpan, keySpan);
      }

      var buffer = CharBufferWriterPool.Rent();

      try
      {
         if (_formatter.TryWrite(localeSpan, keySpan, [], buffer))
         {
            return new string(buffer.WrittenSpan);
         }
      }
      finally
      {
         CharBufferWriterPool.Return(buffer);
      }

      return _fallback.GetString(language ?? string.Empty, key);
   }

   private static DictionaryPipelineLocalizer CreateDefaultFallback(ILocalizationCatalogRegistry registry)
   {
      ArgumentNullException.ThrowIfNull(registry);
      return new DictionaryPipelineLocalizer(registry.DefaultLocale.Canonical);
   }
}
