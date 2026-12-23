using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator;

public sealed partial class LocalizationGenerator
{
   private const string DiagnosticCategory = "Beskar.Localization";

   internal static readonly Dictionary<string, DiagnosticDescriptor> DiagnosticDescriptors = CreateDescriptors();

   private static Dictionary<string, DiagnosticDescriptor> CreateDescriptors()
   {
      DiagnosticDescriptor[] rules =
      [
         new("BLOC001", "Catalog type must be partial and non-generic", "Type '{0}' annotated with [LocalizationCatalog] and all enclosing types must be declared partial and must not be generic.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC002", "Invalid BCP-47 locale tag", "'{0}' is not a valid BCP-47 locale tag ({1}).", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC003", "No catalog files matched", "No .json or .po AdditionalFiles matched localization catalog '{0}' (base name '{1}'). Ensure catalog files are included as <AdditionalFiles> in the project.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC004", "Missing default locale catalog", "Default locale '{0}' was not found among the AdditionalFiles matched for localization catalog '{1}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC005", "Malformed catalog file syntax", "Failed to parse catalog file '{0}': {1}", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC006", "Duplicate localization key", "Duplicate localization key '{0}' found in catalog file '{1}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC007", "Missing translation key", "Locale '{0}' is missing translation for key '{1}' defined in default locale '{2}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC008", "Extra orphaned translation key", "Locale '{0}' defines extra key '{1}' that does not exist in default locale '{2}'.", DiagnosticCategory, DiagnosticSeverity.Warning, true),
         new("BLOC009", "Placeholder mismatch across locales", "Locale '{0}' key '{1}' has mismatched placeholders compared to default locale '{2}': {3}.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC010", "Placeholder type mismatch across locales", "Locale '{0}' key '{1}' placeholder '{2}' has type '{3}', which conflicts with default locale type '{4}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC011", "Malformed message template or ICU syntax", "Locale '{0}' key '{1}' has invalid message template syntax: {2}", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC012", "Missing required CLDR plural category", "Locale '{0}' key '{1}' plural expression '{2}' is missing CLDR plural category '{3}' required for locale '{0}'.", DiagnosticCategory, DiagnosticSeverity.Warning, true),
         new("BLOC013", "Fuzzy or empty translation entry", "Locale '{0}' key '{1}' is marked fuzzy or has an empty translation value.", DiagnosticCategory, DiagnosticSeverity.Warning, true),
         new("BLOC014", "Conflicting generated C# identifier", "Key '{0}' in catalog '{1}' generates C# identifier '{2}', which collides with '{3}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC015", "Duplicate locale file for catalog", "Catalog '{0}' matched multiple files for locale '{1}': '{2}' and '{3}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC016", "Invalid or cyclic fallback or alias mapping", "Catalog '{0}' declares an invalid or cyclic locale fallback/alias mapping involving '{1}'.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC017", "Missing required locale catalog", "Catalog '{0}' requires locale '{1}' via RequiredLocales, but no matching AdditionalFile was found.", DiagnosticCategory, DiagnosticSeverity.Error, true),
         new("BLOC018", "Select branch mismatch across locales", "Locale '{0}' key '{1}' select expression '{2}' is missing branch '{3}' declared in default locale '{4}'.", DiagnosticCategory, DiagnosticSeverity.Warning, true)
      ];

      var map = new Dictionary<string, DiagnosticDescriptor>(rules.Length, StringComparer.Ordinal);

      for (var i = 0; i < rules.Length; i++)
      {
         map[rules[i].Id] = rules[i];
      }

      return map;
   }
}
