namespace Beskar.Localization.Pages;

/// <summary>
/// Represents an SEO <c>&lt;link rel="alternate" hreflang="..." href="..." /&gt;</c> locale alternate entry.
/// </summary>
public readonly record struct AlternateLocaleLink(
   string HrefLang,
   string Href,
   bool IsDefault);
