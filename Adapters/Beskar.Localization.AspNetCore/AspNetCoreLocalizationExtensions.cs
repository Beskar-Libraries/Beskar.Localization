using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.AspNetCore;

/// <summary>
/// C# 14 extension members registering and reading Beskar.Localization inside ASP.NET Core applications.
/// </summary>
public static class AspNetCoreLocalizationExtensions
{
   extension(ILocalizationBuilder builder)
   {
      /// <summary>Configures <see cref="RequestLocalizationOptions"/> for <see cref="LocalizationMiddleware"/>.</summary>
      public ILocalizationBuilder AddAspNetCore(Action<RequestLocalizationOptions>? configure = null)
      {
         ArgumentNullException.ThrowIfNull(builder);

         RequestLocalizationOptions? existing = null;

         for (var i = builder.Services.Count - 1; i >= 0; i--)
         {
            if (builder.Services[i].ServiceType == typeof(RequestLocalizationOptions)
               && builder.Services[i].ImplementationInstance is RequestLocalizationOptions registered)
            {
               existing = registered;
               break;
            }
         }

         if (existing is not null)
         {
            configure?.Invoke(existing);
         }
         else
         {
            var options = new RequestLocalizationOptions();
            configure?.Invoke(options);
            builder.Services.TryAddSingleton(options);
         }

         return builder;
      }
   }

   extension(IApplicationBuilder app)
   {
      /// <summary>Adds <see cref="LocalizationMiddleware"/> to the ASP.NET Core request pipeline.</summary>
      public IApplicationBuilder UseBeskarLocalization()
      {
         ArgumentNullException.ThrowIfNull(app);
         return app.UseMiddleware<LocalizationMiddleware>();
      }
   }

   extension(HttpContext httpContext)
   {
      /// <summary>Returns the resolved <see cref="ILocalizationContext"/> for the current HTTP request, if present.</summary>
      public ILocalizationContext? GetLocalizationContext()
      {
         ArgumentNullException.ThrowIfNull(httpContext);
         return httpContext.Items.TryGetValue(typeof(ILocalizationContext), out var value)
            ? value as ILocalizationContext
            : null;
      }

      /// <summary>Returns the resolved <see cref="LocaleTag"/> for the current HTTP request, or <see cref="LocaleTag.English"/> if middleware has not run.</summary>
      public LocaleTag GetLocale()
         => httpContext.GetLocalizationContext()?.Locale ?? LocaleTag.English;
   }
}
