namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Deferred localizable message descriptor passed between Validation, Pipelines, Audit, and Pages before final rendering.
/// </summary>
public readonly record struct LocalizedMessage(
   LocalizationKey Key,
   string? DefaultText = null,
   LocalizationArgument[]? Arguments = null)
{
   /// <summary>Gets whether this message has any formatting arguments.</summary>
   public bool HasArguments => Arguments is { Length: > 0 };

   /// <summary>Creates a localized message with zero formatting arguments.</summary>
   public static LocalizedMessage FromKey(string key, string? defaultText = null)
      => new(new LocalizationKey(key), defaultText);

   /// <summary>Creates a localized message with strongly-typed non-boxed arguments.</summary>
   public static LocalizedMessage Create(string key, params LocalizationArgument[] arguments)
      => new(new LocalizationKey(key), null, arguments);
}
