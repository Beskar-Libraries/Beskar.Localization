using Beskar.Audit.Contracts.Delegates;
using Beskar.Audit.Contracts.Interfaces;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.Audit;

/// <summary>
/// C# 14 extension members wiring Beskar.Localization into Beskar.Audit template overrides and record formatting
/// from <see cref="ILocalizationBuilder"/>.
/// </summary>
public static class AuditLocalizationBuilderExtensions
{
   extension(ILocalizationBuilder builder)
   {
      /// <summary>Registers <see cref="CatalogAuditTemplateOverrideProvider"/>, <see cref="LocalizedAuditRecordFormatter"/>, and <see cref="AuditRecordLocalizedFormatter"/>.</summary>
      public ILocalizationBuilder AddAuditLocalization(string keyPrefix = "audit.")
      {
         ArgumentNullException.ThrowIfNull(builder);

         RegisterAuditLocalization(builder.Services, keyPrefix);
         return builder;
      }
   }

   internal static void RegisterAuditLocalization(IServiceCollection services, string keyPrefix)
   {
      services.Replace(ServiceDescriptor.Singleton<IAuditTemplateOverrideProvider>(sp =>
         new CatalogAuditTemplateOverrideProvider(
            sp.GetRequiredService<ILocalizationCatalogRegistry>(),
            sp.GetService<ILocalizationOverrideProvider>(),
            keyPrefix)));

      services.Replace(ServiceDescriptor.Singleton(sp =>
         new LocalizedAuditRecordFormatter(
            sp.GetRequiredService<ILocalizationFormatter>(),
            sp.GetRequiredService<ILocalizationCatalogRegistry>(),
            keyPrefix,
            sp.GetService<IAuditEventCatalog>())));

      services.Replace(ServiceDescriptor.Singleton<AuditRecordLocalizedFormatter>(sp =>
         sp.GetRequiredService<LocalizedAuditRecordFormatter>().AsDelegate()));
   }
}
