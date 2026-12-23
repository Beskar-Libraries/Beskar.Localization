namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Provides access to the ambient <see cref="ILocalizationContext"/> for the current asynchronous execution flow.
/// </summary>
public interface ILocalizationContextAccessor
{
   /// <summary>Gets or sets the active <see cref="ILocalizationContext"/>.</summary>
   public ILocalizationContext? Current { get; set; }

   /// <summary>Pushes <paramref name="context"/> onto the ambient scope and restores the previous context when disposed.</summary>
   public IDisposable Push(ILocalizationContext context);
}
