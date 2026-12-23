using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Tests.Fixtures;

[LocalizationCatalog(
   BaseName = "PoCatalog",
   DefaultLocale = "en",
   Format = CatalogSourceFormat.Po)]
public partial class PoCatalog;
