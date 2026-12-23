using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// CLDR TR35 plural categories shared by cardinal and ordinal plural rules.
/// </summary>
[FastEnum]
public enum PluralCategory : byte
{
   /// <summary>Zero plural category (for example, Arabic n = 0 or Welsh n = 0).</summary>
   Zero = 0,

   /// <summary>Singular plural category.</summary>
   One = 1,

   /// <summary>Dual plural category (for example, Arabic, Hebrew, Slovenian, Welsh).</summary>
   Two = 2,

   /// <summary>Paucal or few plural category (for example, Polish, Russian, Arabic, Czech).</summary>
   Few = 3,

   /// <summary>Many plural category (for example, Polish, Russian, Arabic, French millions).</summary>
   Many = 4,

   /// <summary>General catch-all plural category required by every CLDR rule set.</summary>
   Other = 5
}
