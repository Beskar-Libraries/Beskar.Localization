using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Distinguishes CLDR cardinal counting rules from ordinal ranking rules.
/// </summary>
[FastEnum]
public enum PluralRuleKind : byte
{
   /// <summary>Cardinal counting plural rules (for example, 1 item, 2 items).</summary>
   Cardinal = 0,

   /// <summary>Ordinal ranking plural rules (for example, 1st, 2nd, 3rd, 4th).</summary>
   Ordinal = 1
}
