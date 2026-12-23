using Beskar.Memory.Code.EnumGenerator.Attributes;

namespace Beskar.Localization.Contracts.Enums;

/// <summary>
/// Writing direction of a locale script for UI and HTML <c>dir</c> attribute rendering.
/// </summary>
[FastEnum]
public enum TextDirection : byte
{
   /// <summary>Left-to-right writing direction (<c>ltr</c>).</summary>
   LeftToRight = 0,

   /// <summary>Right-to-left writing direction (<c>rtl</c>).</summary>
   RightToLeft = 1,

   /// <summary>Browser or consumer auto-detected direction (<c>auto</c>).</summary>
   Auto = 2
}
