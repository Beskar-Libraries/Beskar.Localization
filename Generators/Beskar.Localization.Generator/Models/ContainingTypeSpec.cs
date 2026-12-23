namespace Beskar.Localization.Generator.Models;

internal readonly record struct ContainingTypeSpec(
   string Accessibility,
   bool IsReadOnly,
   string Keyword,
   string Name);
