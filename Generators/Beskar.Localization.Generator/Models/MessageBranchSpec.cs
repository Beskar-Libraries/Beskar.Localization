using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal readonly record struct MessageBranchSpec(
   string Selector,
   bool IsExactNumeric,
   long ExactNumericValue,
   SequenceArray<MessageNodeSpec> Children);
