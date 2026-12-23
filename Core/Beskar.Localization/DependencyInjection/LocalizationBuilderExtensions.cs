using System.Diagnostics.CodeAnalysis;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Runtime;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Beskar.Localization.DependencyInjection;

/// <summary>
/// Fluent C# 14 extension members for configuring <see cref="ILocalizationBuilder"/>.
/// </summary>
public static class LocalizationBuilderExtensions
{
   extension(ILocalizationBuilder builder)
   {
      /// <summary>Registers a pre-constructed <see cref="ILocalizationCatalog"/> singleton (such as a source-generated <c>Catalog.Instance</c>).</summary>
      public ILocalizationBuilder AddCatalog(ILocalizationCatalog catalog)
      {
         ArgumentNullException.ThrowIfNull(builder);
         ArgumentNullException.ThrowIfNull(catalog);

         builder.Services.AddSingleton(catalog);
         return builder;
      }

      /// <summary>Registers a concrete <typeparamref name="TCatalog"/> type as both itself and <see cref="ILocalizationCatalog"/>.</summary>
      public ILocalizationBuilder AddCatalog<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TCatalog>()
         where TCatalog : class, ILocalizationCatalog
      {
         ArgumentNullException.ThrowIfNull(builder);

         builder.Services.TryAddSingleton<TCatalog>();
         builder.Services.AddSingleton<ILocalizationCatalog>(static sp => sp.GetRequiredService<TCatalog>());
         return builder;
      }

      /// <summary>Registers a concrete <typeparamref name="TCatalog"/> singleton instance as both <typeparamref name="TCatalog"/> and <see cref="ILocalizationCatalog"/>.</summary>
      public ILocalizationBuilder AddCatalog<TCatalog>(TCatalog catalog)
         where TCatalog : class, ILocalizationCatalog
      {
         ArgumentNullException.ThrowIfNull(builder);
         ArgumentNullException.ThrowIfNull(catalog);

         builder.Services.TryAddSingleton(catalog);
         builder.Services.AddSingleton<ILocalizationCatalog>(catalog);
         return builder;
      }

      /// <summary>Registers an <see cref="ILocalizationOverrideProvider"/> instance for runtime wording overrides.</summary>
      public ILocalizationBuilder UseOverrideProvider(ILocalizationOverrideProvider provider)
      {
         ArgumentNullException.ThrowIfNull(builder);
         ArgumentNullException.ThrowIfNull(provider);

         builder.Services.Replace(ServiceDescriptor.Singleton(provider));
         return builder;
      }

      /// <summary>Registers a bounded in-memory <see cref="InMemoryLocalizationOverrideProvider"/> configured via <paramref name="configure"/>.</summary>
      public ILocalizationBuilder UseInMemoryOverrides(Action<InMemoryLocalizationOverrideProvider>? configure = null, int maxEntries = 10_000)
      {
         ArgumentNullException.ThrowIfNull(builder);

         var provider = new InMemoryLocalizationOverrideProvider(maxEntries);
         configure?.Invoke(provider);

         builder.Services.Replace(ServiceDescriptor.Singleton(provider));
         builder.Services.Replace(ServiceDescriptor.Singleton<ILocalizationOverrideProvider>(provider));
         return builder;
      }
   }
}
