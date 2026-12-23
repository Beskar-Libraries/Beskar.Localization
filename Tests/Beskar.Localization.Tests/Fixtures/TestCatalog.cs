using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Tests.Fixtures;

[LocalizationCatalog(
   BaseName = "TestCatalog",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   EmitPseudoLocale = true)]
[LocalizationFallback("de-CH", "de")]
[LocalizationAlias("ar-EG", "ar")]
public partial class TestCatalog;
