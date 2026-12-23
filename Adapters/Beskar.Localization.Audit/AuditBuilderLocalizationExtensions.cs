using Beskar.Audit.Contracts.Interfaces;

namespace Beskar.Localization.Audit;

/// <summary>
/// C# 14 extension members wiring Beskar.Localization directly into <see cref="IAuditBuilder"/>.
/// </summary>
public static class AuditBuilderLocalizationExtensions
{
   extension(IAuditBuilder builder)
   {
      /// <summary>Replaces Beskar.Audit template overrides and localized record formatting with Beskar.Localization catalogs.</summary>
      public IAuditBuilder UseBeskarLocalization(string keyPrefix = "audit.")
      {
         ArgumentNullException.ThrowIfNull(builder);

         AuditLocalizationBuilderExtensions.RegisterAuditLocalization(builder.Services, keyPrefix);
         return builder;
      }
   }
}
