using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Runtime configuration governing fallback resolution, missing keys, escaping, and pseudo-localization.
/// </summary>
public sealed class LocalizationFormattingOptions
{
   private int _maxOutputLength = 65_536;

   /// <summary>Gets or sets the locale fallback resolution strategy.</summary>
   public LocaleFallbackStrategy FallbackStrategy { get; set; } = LocaleFallbackStrategy.Bcp47SubtagAndDefault;

   /// <summary>Gets or sets the behavior when a dynamic lookup key cannot be found.</summary>
   public MissingKeyBehavior MissingKeyBehavior { get; set; } = MissingKeyBehavior.FallbackToDefault;

   /// <summary>Gets or sets the default output escaping mode for interpolated runtime values.</summary>
   public TextEscapeMode EscapeMode { get; set; } = TextEscapeMode.None;

   /// <summary>Gets or sets whether synthetic pseudo-localization locales (<c>qps-ploc</c>, <c>qps-plocm</c>) are active.</summary>
   public bool EnablePseudoLocalization { get; set; }

   /// <summary>Gets or sets the maximum permitted runtime template expansion size in characters (minimum 64).</summary>
   public int MaxOutputLength
   {
      get => _maxOutputLength;
      set => _maxOutputLength = value >= 64
         ? value
         : throw new ArgumentOutOfRangeException(nameof(value), "MaxOutputLength must be at least 64 characters.");
   }
}
