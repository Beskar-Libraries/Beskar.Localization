using System.Diagnostics.CodeAnalysis;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Provides optional runtime message template overrides (for example, per-tenant CMS or database wording) layered cleanly over compiled catalogs.
/// </summary>
public interface ILocalizationOverrideProvider
{
   /// <summary>Attempts to resolve a runtime template override for <paramref name="locale"/> and <paramref name="key"/> in an optional tenant <paramref name="scopeId"/>.</summary>
   public bool TryGetOverride(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<char> scopeId,
      [NotNullWhen(true)] out string? template);
}
