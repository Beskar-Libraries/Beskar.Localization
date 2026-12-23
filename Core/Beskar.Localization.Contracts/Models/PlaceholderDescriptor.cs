using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Compile-time metadata describing a single placeholder parameter in a catalog message.
/// </summary>
public readonly record struct PlaceholderDescriptor(
   string Name,
   PlaceholderTypeKind Kind,
   string? Format = null);
