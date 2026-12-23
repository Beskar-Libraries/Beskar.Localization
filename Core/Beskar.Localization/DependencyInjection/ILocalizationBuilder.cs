using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.DependencyInjection;

/// <summary>
/// Fluent builder contract for configuring Beskar.Localization catalogs, overrides, formatting options, and ecosystem adapters.
/// </summary>
public interface ILocalizationBuilder
{
   /// <summary>Gets the underlying <see cref="IServiceCollection"/>.</summary>
   public IServiceCollection Services { get; }
}
