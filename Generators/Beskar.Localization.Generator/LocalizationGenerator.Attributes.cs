using Microsoft.CodeAnalysis;

namespace Beskar.Localization.Generator;

public sealed partial class LocalizationGenerator
{
   internal const string CatalogAttributeMetadataName = "Beskar.Localization.Contracts.Attributes.LocalizationCatalogAttribute";
   internal const string FallbackAttributeMetadataName = "Beskar.Localization.Contracts.Attributes.LocalizationFallbackAttribute";
   internal const string AliasAttributeMetadataName = "Beskar.Localization.Contracts.Attributes.LocalizationAliasAttribute";

   private static string GetAccessibilityKeyword(Accessibility accessibility)
      => accessibility switch
      {
         Accessibility.Public => "public",
         Accessibility.Internal => "internal",
         Accessibility.Protected => "protected",
         Accessibility.ProtectedOrInternal => "protected internal",
         Accessibility.ProtectedAndInternal => "private protected",
         Accessibility.Private => "private",
         _ => "internal"
      };

   private static bool TryGetNamedArg<T>(AttributeData attribute, string name, out T value)
   {
      var args = attribute.NamedArguments;

      for (var i = 0; i < args.Length; i++)
      {
         if (args[i].Key == name && args[i].Value.Value is T typed)
         {
            value = typed;
            return true;
         }
      }

      value = default!;
      return false;
   }

   private static bool TryGetNamedStringArray(AttributeData attribute, string name, out string[] values)
   {
      var args = attribute.NamedArguments;

      for (var i = 0; i < args.Length; i++)
      {
         if (args[i].Key == name && args[i].Value.Kind == TypedConstantKind.Array && !args[i].Value.IsNull)
         {
            var raw = args[i].Value.Values;
            var list = new List<string>(raw.Length);

            for (var j = 0; j < raw.Length; j++)
            {
               if (raw[j].Value is string s && !string.IsNullOrWhiteSpace(s))
               {
                  list.Add(s);
               }
            }

            values = list.ToArray();
            return true;
         }
      }

      values = [];
      return false;
   }

   private static DiagnosticSeverity ToRoslynSeverity(byte configuredSeverity)
      => configuredSeverity switch
      {
         0 => DiagnosticSeverity.Error,
         1 => DiagnosticSeverity.Warning,
         2 => DiagnosticSeverity.Info,
         3 => DiagnosticSeverity.Hidden,
         _ => DiagnosticSeverity.Error
      };
}
