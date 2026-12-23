using Beskar.Localization.Contracts.Interfaces;
using Beskar.Pipelines.Contracts.Interfaces;
using Beskar.Pipelines.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.Pipelines;

/// <summary>
/// C# 14 extension members wiring Beskar.Localization catalogs directly into <see cref="IPipelineBuilder"/>.
/// </summary>
public static class PipelineLocalizationExtensions
{
   extension(IPipelineBuilder builder)
   {
      /// <summary>
      /// Replaces <see cref="IPipelineLocalizer"/> with <see cref="CatalogPipelineLocalizer"/> and optionally synchronizes
      /// <see cref="LanguageOptions"/> with the registered <see cref="ILocalizationCatalogRegistry"/>.
      /// </summary>
      public IPipelineBuilder UseBeskarLocalization(
         bool syncLanguageOptions = true,
         bool fallbackToBuiltInMessages = true,
         bool includePseudoLocales = false,
         Action<LanguageOptions>? configureLanguageOptions = null)
      {
         ArgumentNullException.ThrowIfNull(builder);

         builder.Services.Replace(ServiceDescriptor.Singleton<IPipelineLocalizer>(sp =>
         {
            var formatter = sp.GetRequiredService<ILocalizationFormatter>();
            var registry = sp.GetRequiredService<ILocalizationCatalogRegistry>();
            IPipelineLocalizer? fallback = fallbackToBuiltInMessages
               ? new DictionaryPipelineLocalizer(registry.DefaultLocale.Canonical)
               : null;

            return new CatalogPipelineLocalizer(formatter, registry, fallback);
         }));

         if (syncLanguageOptions)
         {
            builder.Services.Replace(ServiceDescriptor.Singleton(sp =>
            {
               var registry = sp.GetRequiredService<ILocalizationCatalogRegistry>();
               var supported = registry.SupportedLocales;
               var languages = new List<string>(supported.Count);

               for (var i = 0; i < supported.Count; i++)
               {
                  var locale = supported[i];

                  if (!includePseudoLocales && locale.IsPseudoLocale)
                  {
                     continue;
                  }

                  languages.Add(locale.Canonical);
               }

               var options = new LanguageOptions
               {
                  SupportedLanguages = languages.Count > 0 ? [.. languages] : [registry.DefaultLocale.Canonical],
                  DefaultLanguage = registry.DefaultLocale.Canonical
               };

               configureLanguageOptions?.Invoke(options);
               return options;
            }));
         }

         return builder;
      }
   }
}
