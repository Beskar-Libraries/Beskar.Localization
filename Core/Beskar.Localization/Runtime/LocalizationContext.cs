using System.Globalization;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;

namespace Beskar.Localization.Runtime;

/// <summary>
/// Immutable <see cref="ILocalizationContext"/> implementation capturing resolved locale, cached culture, text direction, and optional tenant scope.
/// </summary>
public sealed class LocalizationContext : ILocalizationContext
{
   /// <inheritdoc />
   public LocaleTag Locale { get; }

   /// <inheritdoc />
   public CultureInfo Culture { get; }

   /// <inheritdoc />
   public TextDirection Direction => Locale.Direction;

   /// <inheritdoc />
   public string? ScopeId { get; }

   /// <summary>Initializes a new <see cref="LocalizationContext"/> for <paramref name="locale"/> and optional <paramref name="scopeId"/>.</summary>
   public LocalizationContext(LocaleTag locale, string? scopeId = null)
   {
      Locale = locale.IsEmpty ? LocaleTag.English : locale;
      Culture = LocalizationCultureCache.Get(Locale.Canonical.AsSpan());
      ScopeId = string.IsNullOrWhiteSpace(scopeId) ? null : scopeId;
   }

   /// <summary>Creates a <see cref="LocalizationContext"/> from a BCP-47 locale tag span, falling back to <see cref="LocaleTag.English"/> if invalid.</summary>
   public static LocalizationContext FromTag(ReadOnlySpan<char> locale, string? scopeId = null)
      => new(LocaleTag.TryParse(locale, CultureInfo.InvariantCulture, out var tag) ? tag : LocaleTag.English, scopeId);
}
