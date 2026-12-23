using Beskar.Localization.Contracts.Interfaces;

namespace Beskar.Localization.Runtime;

/// <summary>
/// <see cref="AsyncLocal{T}"/>-backed ambient <see cref="ILocalizationContextAccessor"/> with deterministic push/pop scope guards.
/// </summary>
public sealed class AmbientLocalizationContextAccessor : ILocalizationContextAccessor
{
   private readonly AsyncLocal<ILocalizationContext?> _current = new();

   /// <inheritdoc />
   public ILocalizationContext? Current
   {
      get => _current.Value;
      set => _current.Value = value;
   }

   /// <inheritdoc />
   public IDisposable Push(ILocalizationContext context)
   {
      ArgumentNullException.ThrowIfNull(context);

      var previous = _current.Value;
      _current.Value = context;
      return new LocalizationContextScopeGuard(_current, previous);
   }
}
