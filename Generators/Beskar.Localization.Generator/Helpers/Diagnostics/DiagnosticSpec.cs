using Beskar.Localization.Generator.Helpers.Memory;
using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator.Helpers.Diagnostics;

internal readonly record struct DiagnosticSpec(
   string DiagnosticId,
   SequenceArray<string> Arguments,
   LocationSpec? Location = null,
   DiagnosticSeverity? SeverityOverride = null);
