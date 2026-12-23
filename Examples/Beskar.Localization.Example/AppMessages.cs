using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Example;

/// <summary>
/// Primary compile-time JSON catalog compiled across English, German, Polish, Arabic, and synthetic pseudo-locale.
/// </summary>
[LocalizationCatalog(
   BaseName = "AppMessages",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   EmitNestedGroups = true,
   EmitUtf8Methods = true,
   EmitDynamicLookup = true,
   EmitPseudoLocale = true)]
[LocalizationFallback("de-CH", "de")]
[LocalizationAlias("ar-SA", "ar")]
public partial class AppMessages;
