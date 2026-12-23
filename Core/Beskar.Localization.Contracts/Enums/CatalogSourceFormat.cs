using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Supported compile-time and runtime message catalog file formats.
/// </summary>
[FastEnum]
public enum CatalogSourceFormat : byte
{
   /// <summary>Infer format automatically from file extension (<c>.json</c> or <c>.po</c>).</summary>
   Auto = 0,

   /// <summary>Nested or flat JSON message catalog.</summary>
   Json = 1,

   /// <summary>GNU Gettext Portable Object (<c>.po</c>) message catalog.</summary>
   Po = 2
}
