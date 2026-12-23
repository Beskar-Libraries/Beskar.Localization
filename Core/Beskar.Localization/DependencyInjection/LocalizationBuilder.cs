using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.DependencyInjection;

/// <summary>
/// Default <see cref="ILocalizationBuilder"/> implementation wrapping an <see cref="IServiceCollection"/>.
/// </summary>
internal sealed class LocalizationBuilder(IServiceCollection services) : ILocalizationBuilder
{
   /// <inheritdoc />
   public IServiceCollection Services { get; } = services;
}
