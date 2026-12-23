using System.Globalization;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Contracts.Interfaces;

/// <summary>
/// Active ambient or request-scoped localization context.
/// </summary>
public interface ILocalizationContext
{
   /// <summary>Gets the active canonical BCP-47 locale tag.</summary>
   public LocaleTag Locale { get; }

   /// <summary>Gets the read-only <see cref="CultureInfo"/> corresponding to <see cref="Locale"/>.</summary>
   public CultureInfo Culture { get; }

   /// <summary>Gets the writing direction (<see cref="TextDirection"/>) for <see cref="Locale"/>.</summary>
   public TextDirection Direction { get; }

   /// <summary>Gets an optional tenant or scope identifier used for per-tenant runtime template overrides.</summary>
   public string? ScopeId { get; }
}
