using Beskar.Localization.Generator.Helpers.Memory;

namespace Beskar.Localization.Generator.Helpers.Diagnostics;

internal readonly record struct MaybeSpec<T>(
   bool HasValue,
   T Value,
   SequenceArray<DiagnosticSpec> Diagnostics);
