using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Configurable build-time diagnostic severity for catalog completeness and hygiene checks.
/// </summary>
[FastEnum]
public enum LocalizationDiagnosticSeverity : byte
{
   /// <summary>Fail the build when the rule is violated.</summary>
   Error = 0,

   /// <summary>Emit a compiler warning when the rule is violated.</summary>
   Warning = 1,

   /// <summary>Emit an informational diagnostic.</summary>
   Info = 2,

   /// <summary>Suppress the diagnostic.</summary>
   Hidden = 3
}
