using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Example.AspNetCore;

/// <summary>
/// Compile-time JSON catalog compiled for the ASP.NET Core example across English, German, Polish, Arabic, and pseudo-locale.
/// </summary>
[LocalizationCatalog(
   BaseName = "WebMessages",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   EmitNestedGroups = true,
   EmitUtf8Methods = true,
   EmitDynamicLookup = true,
   EmitPseudoLocale = true)]
[LocalizationFallback("de-CH", "de")]
[LocalizationFallback("de-AT", "de")]
public partial class WebMessages;
