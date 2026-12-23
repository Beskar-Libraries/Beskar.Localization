using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Adapters.Tests.Fixtures;

[LocalizationCatalog(
   BaseName = "AdapterCatalog",
   DefaultLocale = "en",
   EmitPseudoLocale = true)]
public partial class AdapterCatalog;
