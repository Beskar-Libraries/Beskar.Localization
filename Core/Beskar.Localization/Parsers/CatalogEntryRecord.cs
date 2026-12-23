using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Parsers;

/// <summary>
/// Immutable runtime catalog entry parsed from JSON or GNU Gettext PO sources.
/// </summary>
public sealed record CatalogEntryRecord(
   string Key,
   string Template,
   string? Description = null,
   bool IsFuzzy = false,
   IReadOnlyDictionary<PluralCategory, string>? PluralTemplates = null);
