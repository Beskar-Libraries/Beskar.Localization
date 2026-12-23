using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Runtime;
using Beskar.Localization.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.DependencyInjection;

/// <summary>
/// Dependency injection entry points for registering Beskar.Localization core services.
/// </summary>
public static class LocalizationServiceCollectionExtensions
{
   extension(IServiceCollection services)
   {
      /// <summary>Registers Beskar.Localization core services, catalog registry, formatter, ambient context accessor, and metrics.</summary>
      public ILocalizationBuilder AddBeskarLocalization(Action<LocalizationFormattingOptions>? configureOptions = null)
      {
         ArgumentNullException.ThrowIfNull(services);

         LocalizationFormattingOptions? existingOptions = null;

         for (var i = services.Count - 1; i >= 0; i--)
         {
            if (services[i].ServiceType == typeof(LocalizationFormattingOptions)
               && services[i].ImplementationInstance is LocalizationFormattingOptions registered)
            {
               existingOptions = registered;
               break;
            }
         }

         if (existingOptions is not null)
         {
            configureOptions?.Invoke(existingOptions);
         }
         else
         {
            var options = new LocalizationFormattingOptions();
            configureOptions?.Invoke(options);
            services.TryAddSingleton(options);
         }
         services.TryAddSingleton<LocalizationMetrics>();
         services.TryAddSingleton<ILocalizationContextAccessor, AmbientLocalizationContextAccessor>();

         services.TryAddSingleton<ILocalizationCatalogRegistry>(static sp =>
            new CompositeLocalizationCatalogRegistry(sp.GetServices<ILocalizationCatalog>()));

         services.TryAddSingleton<DefaultLocalizationFormatter>(static sp =>
            new DefaultLocalizationFormatter(
               sp.GetRequiredService<ILocalizationCatalogRegistry>(),
               sp.GetRequiredService<LocalizationFormattingOptions>(),
               sp.GetService<ILocalizationOverrideProvider>(),
               sp.GetService<LocalizationMetrics>()));

         services.TryAddSingleton<ILocalizationFormatter>(static sp =>
            sp.GetRequiredService<DefaultLocalizationFormatter>());

         services.TryAddSingleton<ILocalizedMessageSource>(static sp =>
            sp.GetRequiredService<DefaultLocalizationFormatter>());

         return new LocalizationBuilder(services);
      }
   }
}
