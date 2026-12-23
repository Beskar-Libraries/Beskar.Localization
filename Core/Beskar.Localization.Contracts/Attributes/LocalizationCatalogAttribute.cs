using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Attributes;

/// <summary>
/// Marks a partial type as a compile-time localization catalog generated from JSON or GNU Gettext PO <c>AdditionalFiles</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, AllowMultiple = false, Inherited = false)]
public sealed class LocalizationCatalogAttribute : Attribute
{
   /// <summary>Gets or sets the catalog base name prefix used to match AdditionalFiles (for example, <c>"AppMessages"</c> matching <c>AppMessages.en.json</c> or <c>AppMessages/en.json</c>). Defaults to the annotated type name.</summary>
   public string? BaseName { get; set; }

   /// <summary>Gets or sets the primary default BCP-47 locale tag used as the schema source of truth (default <c>"en"</c>).</summary>
   public string DefaultLocale { get; set; } = "en";

   /// <summary>Gets or sets the expected file format (<see cref="CatalogSourceFormat.Auto"/> inspects <c>.json</c> and <c>.po</c> extensions).</summary>
   public CatalogSourceFormat Format { get; set; } = CatalogSourceFormat.Auto;

   /// <summary>Gets or sets optional required BCP-47 locales that must all be present at compile time.</summary>
   public string[]? RequiredLocales { get; set; }

   /// <summary>Gets or sets whether dotted or nested keys generate fluent nested group structs (default <see langword="true"/>).</summary>
   public bool EmitNestedGroups { get; set; } = true;

   /// <summary>Gets or sets whether UTF-8 <c>IBufferWriter&lt;byte&gt;</c> write methods with UTF-8 string literals are emitted (default <see langword="true"/>).</summary>
   public bool EmitUtf8Methods { get; set; } = true;

   /// <summary>Gets or sets whether runtime dynamic string/template lookup and <c>ILocalizationCatalog</c> implementation are emitted (default <see langword="true"/>).</summary>
   public bool EmitDynamicLookup { get; set; } = true;

   /// <summary>Gets or sets whether a pseudo-localized <c>qps-ploc</c> synthetic locale is generated for UI testing (default <see langword="false"/>).</summary>
   public bool EmitPseudoLocale { get; set; }

   /// <summary>Gets or sets diagnostic severity when a non-default locale is missing a key declared in <see cref="DefaultLocale"/> (default <see cref="LocalizationDiagnosticSeverity.Error"/>).</summary>
   public LocalizationDiagnosticSeverity MissingKeySeverity { get; set; } = LocalizationDiagnosticSeverity.Error;

   /// <summary>Gets or sets diagnostic severity when a non-default locale contains keys absent from <see cref="DefaultLocale"/> (default <see cref="LocalizationDiagnosticSeverity.Warning"/>).</summary>
   public LocalizationDiagnosticSeverity ExtraKeySeverity { get; set; } = LocalizationDiagnosticSeverity.Warning;

   /// <summary>Gets or sets diagnostic severity when a plural message omits a CLDR plural category required by the target locale (default <see cref="LocalizationDiagnosticSeverity.Warning"/>).</summary>
   public LocalizationDiagnosticSeverity MissingPluralCategorySeverity { get; set; } = LocalizationDiagnosticSeverity.Warning;

   /// <summary>Gets or sets diagnostic severity when a PO entry is marked <c>fuzzy</c> or a translation value is empty (default <see cref="LocalizationDiagnosticSeverity.Warning"/>).</summary>
   public LocalizationDiagnosticSeverity FuzzyOrEmptySeverity { get; set; } = LocalizationDiagnosticSeverity.Warning;
}
