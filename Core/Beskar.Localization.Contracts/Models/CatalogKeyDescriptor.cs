namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Compile-time metadata describing a localized message key and its inferred placeholders.
/// </summary>
public readonly record struct CatalogKeyDescriptor(
   string Key,
   string MethodName,
   string GroupPath,
   IReadOnlyList<PlaceholderDescriptor> Placeholders,
   bool HasPlural,
   bool HasSelect,
   string? Description = null);
