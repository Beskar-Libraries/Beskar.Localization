using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CompiledMessageSpec(
   string Key,
   string FlatMethodName,
   string LeafMethodName,
   string KeyConstantName,
   SequenceArray<string> GroupPath,
   string? Description,
   bool HasPlural,
   bool HasSelect,
   SequenceArray<CompiledParameterSpec> Parameters,
   SequenceArray<CompiledLocaleMessageSpec> Translations);
