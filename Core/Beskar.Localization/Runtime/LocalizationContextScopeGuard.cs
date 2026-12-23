using Beskar.Localization.Contracts.Interfaces;

namespace Beskar.Localization.Runtime;

/// <summary>
/// Disposable scope guard restoring the previous ambient <see cref="ILocalizationContext"/> deterministically.
/// </summary>
public sealed class LocalizationContextScopeGuard : IDisposable
{
   private readonly AsyncLocal<ILocalizationContext?> _slot;
   private readonly ILocalizationContext? _previous;
   private int _disposed;

   internal LocalizationContextScopeGuard(AsyncLocal<ILocalizationContext?> slot, ILocalizationContext? previous)
   {
      _slot = slot;
      _previous = previous;
   }

   /// <inheritdoc />
   public void Dispose()
   {
      if (Interlocked.Exchange(ref _disposed, 1) == 0)
      {
         _slot.Value = _previous;
      }
   }
}
