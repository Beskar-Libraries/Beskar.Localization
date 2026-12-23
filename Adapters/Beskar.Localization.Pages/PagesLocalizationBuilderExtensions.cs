using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.Pages;

/// <summary>
/// C# 14 extension members registering Beskar.Pages localization route resolution on <see cref="ILocalizationBuilder"/>.
/// </summary>
public static class PagesLocalizationBuilderExtensions
{
   extension(ILocalizationBuilder builder)
   {
      /// <summary>Registers <see cref="LocalizedRouteResolver"/> wired to the active <see cref="ILocalizationCatalogRegistry"/>.</summary>
      public ILocalizationBuilder AddPagesLocalization(
         bool omitDefaultLocalePrefix = true,
         string baseOrigin = "")
      {
         ArgumentNullException.ThrowIfNull(builder);

         builder.Services.Replace(ServiceDescriptor.Singleton(sp =>
         {
            var registry = sp.GetRequiredService<ILocalizationCatalogRegistry>();
            return new LocalizedRouteResolver(
               registry.SupportedLocales,
               registry.DefaultLocale,
               omitDefaultLocalePrefix,
               baseOrigin);
         }));

         return builder;
      }
   }
}
