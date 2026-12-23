using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Models;

internal sealed record MessageNodeSpec(
   MessageNodeKind Kind,
   string Text,
   string? Format,
   PlaceholderParameterType InferredType,
   int PluralOffset,
   SequenceArray<MessageBranchSpec> Branches);
