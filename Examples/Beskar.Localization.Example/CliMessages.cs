using Beskar.Localization.Contracts.Attributes;
using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Example;

/// <summary>
/// Compile-time GNU Gettext PO catalog demonstrating msgctxt and multi-form Polish plurals.
/// </summary>
[LocalizationCatalog(
   BaseName = "CliMessages",
   DefaultLocale = "en",
   Format = CatalogSourceFormat.Po,
   EmitNestedGroups = true,
   EmitUtf8Methods = true)]
public partial class CliMessages;
