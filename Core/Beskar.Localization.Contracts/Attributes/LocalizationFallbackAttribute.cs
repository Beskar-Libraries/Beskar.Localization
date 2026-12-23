namespace Beskar.Localization.Contracts.Attributes;

/// <summary>
/// Declares a custom compile-time fallback step from <paramref name="locale"/> to <paramref name="fallbackLocale"/> (for example, <c>de-CH</c> to <c>de-AT</c> to <c>de</c>).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = true, Inherited = false)]
public sealed class LocalizationFallbackAttribute(string locale, string fallbackLocale) : Attribute
{
   /// <summary>Gets the source BCP-47 locale tag.</summary>
   public string Locale { get; } = locale;

   /// <summary>Gets the target fallback BCP-47 locale tag.</summary>
   public string FallbackLocale { get; } = fallbackLocale;
}
