using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct ParsedCatalogEntrySpec(
   string Key,
   string Template,
   string? Description,
   bool IsFuzzy,
   SequenceArray<ParsedPlaceholderHintSpec> ParameterHints,
   LocationSpec? Location);
