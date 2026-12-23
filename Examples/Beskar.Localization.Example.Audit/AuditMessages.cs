using Beskar.Localization.Contracts.Attributes;

namespace Beskar.Localization.Example.Audit;

/// <summary>
/// Compile-time JSON catalog supplying localized compliance templates for Beskar.Audit events across EN, DE, PL, and AR.
/// </summary>
[LocalizationCatalog(
   BaseName = "AuditMessages",
   DefaultLocale = "en",
   RequiredLocales = ["en", "de", "pl", "ar"],
   EmitNestedGroups = true,
   EmitUtf8Methods = true,
   EmitDynamicLookup = true)]
public partial class AuditMessages;
