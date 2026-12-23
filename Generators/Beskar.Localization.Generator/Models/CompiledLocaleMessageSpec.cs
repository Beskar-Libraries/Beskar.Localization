using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct CompiledLocaleMessageSpec(
   int LocaleIndex,
   string RawTemplate,
   SequenceArray<MessageNodeSpec> Nodes,
   bool IsFallbackFromDefault);
