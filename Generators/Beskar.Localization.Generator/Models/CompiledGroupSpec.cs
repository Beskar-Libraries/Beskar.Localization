using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal sealed record CompiledGroupSpec(
   string Name,
   string StructName,
   SequenceArray<int> MessageIndices,
   SequenceArray<CompiledGroupSpec> ChildGroups);
