using System.Text;
using System.Text.Json;
using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Parsers;

/// <summary>
/// Zero-reflection, <see cref="Utf8JsonReader"/>-backed runtime parser for nested, flat, and structured JSON message catalogs.
/// </summary>
public static class JsonCatalogParser
{
   private const int MaxDepth = 32;

   /// <summary>Parses a UTF-8 JSON message catalog span into a dictionary of key to <see cref="CatalogEntryRecord"/>.</summary>
   public static IReadOnlyDictionary<string, CatalogEntryRecord> Parse(ReadOnlySpan<byte> utf8Json)
   {
      if (utf8Json.Length >= 3 && utf8Json[0] == 0xEF && utf8Json[1] == 0xBB && utf8Json[2] == 0xBF)
      {
         utf8Json = utf8Json[3..];
      }

      var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions
      {
         AllowTrailingCommas = true,
         CommentHandling = JsonCommentHandling.Skip,
         MaxDepth = MaxDepth
      });

      var entries = new Dictionary<string, CatalogEntryRecord>(StringComparer.Ordinal);

      if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
      {
         throw new FormatException("Localization JSON catalog root must be a JSON object.");
      }

      ReadObject(ref reader, string.Empty, entries, depth: 0);
      return entries;
   }

   /// <summary>Parses a UTF-16 JSON message catalog string into a dictionary of key to <see cref="CatalogEntryRecord"/>.</summary>
   public static IReadOnlyDictionary<string, CatalogEntryRecord> Parse(string json)
   {
      ArgumentNullException.ThrowIfNull(json);
      return Parse(Encoding.UTF8.GetBytes(json));
   }

   private static void ReadObject(
      ref Utf8JsonReader reader,
      string prefix,
      Dictionary<string, CatalogEntryRecord> entries,
      int depth)
   {
      if (depth > MaxDepth)
      {
         throw new FormatException($"Localization JSON catalog exceeds maximum nesting depth ({MaxDepth}).");
      }

      while (reader.Read())
      {
         if (reader.TokenType == JsonTokenType.EndObject)
         {
            return;
         }

         if (reader.TokenType != JsonTokenType.PropertyName)
         {
            throw new FormatException("Expected JSON property name inside localization object.");
         }

         var propertyName = reader.GetString() ?? string.Empty;
         var fullKey = string.IsNullOrEmpty(prefix) ? propertyName : string.Concat(prefix, ".", propertyName);

         if (!reader.Read())
         {
            throw new FormatException($"Unexpected end of JSON after key '{fullKey}'.");
         }

         switch (reader.TokenType)
         {
            case JsonTokenType.String:
               entries[fullKey] = new CatalogEntryRecord(fullKey, reader.GetString() ?? string.Empty);
               break;

            case JsonTokenType.StartObject:
               ReadNestedOrStructuredObject(ref reader, fullKey, entries, depth + 1);
               break;

            default:
               throw new FormatException($"Unsupported JSON token '{reader.TokenType}' for localization key '{fullKey}'.");
         }
      }
   }

   private static void ReadNestedOrStructuredObject(
      ref Utf8JsonReader reader,
      string currentKey,
      Dictionary<string, CatalogEntryRecord> entries,
      int depth)
   {
      var snapshot = reader;

      if (IsStructuredEntryObject(ref snapshot))
      {
         var entry = ReadStructuredEntry(ref reader, currentKey);
         entries[currentKey] = entry;
      }
      else
      {
         ReadObject(ref reader, currentKey, entries, depth);
      }
   }

   private static bool IsStructuredEntryObject(ref Utf8JsonReader reader)
   {
      var hasValueOrPlural = false;
      var startDepth = reader.CurrentDepth;

      while (reader.Read())
      {
         if (reader.TokenType == JsonTokenType.EndObject && reader.CurrentDepth == startDepth)
         {
            break;
         }

         if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth == startDepth + 1)
         {
            var prop = reader.GetString();

            if (!reader.Read())
            {
               return false;
            }

            if (string.Equals(prop, "value", StringComparison.Ordinal))
            {
               if (reader.TokenType != JsonTokenType.String)
               {
                  return false;
               }

               hasValueOrPlural = true;
            }
            else if (string.Equals(prop, "plural", StringComparison.Ordinal))
            {
               if (reader.TokenType != JsonTokenType.StartObject || !IsFlatStringObject(ref reader))
               {
                  return false;
               }

               hasValueOrPlural = true;
            }
            else if (string.Equals(prop, "description", StringComparison.Ordinal)
               || string.Equals(prop, "context", StringComparison.Ordinal))
            {
               if (reader.TokenType != JsonTokenType.String)
               {
                  return false;
               }
            }
            else if (string.Equals(prop, "params", StringComparison.Ordinal))
            {
               if (reader.TokenType != JsonTokenType.StartObject || !IsFlatStringObject(ref reader))
               {
                  return false;
               }
            }
            else
            {
               return false;
            }
         }
      }

      return hasValueOrPlural;
   }

   private static bool IsFlatStringObject(ref Utf8JsonReader reader)
   {
      while (reader.Read())
      {
         if (reader.TokenType == JsonTokenType.EndObject)
         {
            return true;
         }

         if (reader.TokenType != JsonTokenType.PropertyName)
         {
            return false;
         }

         if (!reader.Read() || reader.TokenType != JsonTokenType.String)
         {
            return false;
         }
      }

      return false;
   }

   private static CatalogEntryRecord ReadStructuredEntry(ref Utf8JsonReader reader, string fullKey)
   {
      string? value = null;
      string? description = null;
      Dictionary<PluralCategory, string>? plurals = null;

      while (reader.Read())
      {
         if (reader.TokenType == JsonTokenType.EndObject)
         {
            break;
         }

         if (reader.TokenType != JsonTokenType.PropertyName)
         {
            throw new FormatException($"Expected property name in structured entry '{fullKey}'.");
         }

         var prop = reader.GetString();

         if (!reader.Read())
         {
            throw new FormatException($"Unexpected end of JSON in structured entry '{fullKey}'.");
         }

         if (string.Equals(prop, "value", StringComparison.Ordinal) && reader.TokenType == JsonTokenType.String)
         {
            value = reader.GetString();
         }
         else if (string.Equals(prop, "description", StringComparison.Ordinal) && reader.TokenType == JsonTokenType.String)
         {
            description = reader.GetString();
         }
         else if (string.Equals(prop, "plural", StringComparison.Ordinal) && reader.TokenType == JsonTokenType.StartObject)
         {
            plurals = ReadPluralObject(ref reader, fullKey);
         }
         else if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
         {
            reader.Skip();
         }
      }

      if (value is null && plurals is not null)
      {
         value = BuildIcuPluralTemplate("count", plurals);
      }

      return new CatalogEntryRecord(fullKey, value ?? string.Empty, description, false, plurals);
   }

   private static Dictionary<PluralCategory, string> ReadPluralObject(ref Utf8JsonReader reader, string fullKey)
   {
      var map = new Dictionary<PluralCategory, string>();

      while (reader.Read())
      {
         if (reader.TokenType == JsonTokenType.EndObject)
         {
            break;
         }

         if (reader.TokenType != JsonTokenType.PropertyName)
         {
            throw new FormatException($"Expected plural category name in '{fullKey}'.");
         }

         var categoryName = reader.GetString() ?? string.Empty;

         if (!reader.Read() || reader.TokenType != JsonTokenType.String)
         {
            throw new FormatException($"Expected string value for plural category '{categoryName}' in '{fullKey}'.");
         }

         if (TryParsePluralCategory(categoryName.AsSpan(), out var category))
         {
            map[category] = reader.GetString() ?? string.Empty;
         }
      }

      return map;
   }

   private static bool TryParsePluralCategory(ReadOnlySpan<char> name, out PluralCategory category)
   {
      if (name.Equals("zero", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.Zero;
         return true;
      }

      if (name.Equals("one", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.One;
         return true;
      }

      if (name.Equals("two", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.Two;
         return true;
      }

      if (name.Equals("few", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.Few;
         return true;
      }

      if (name.Equals("many", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.Many;
         return true;
      }

      if (name.Equals("other", StringComparison.OrdinalIgnoreCase))
      {
         category = PluralCategory.Other;
         return true;
      }

      category = PluralCategory.Other;
      return false;
   }

   private static string BuildIcuPluralTemplate(string argName, Dictionary<PluralCategory, string> plurals)
   {
      var sb = new StringBuilder();
      sb.Append('{').Append(argName).Append(", plural,");

      foreach (var pair in plurals)
      {
         var cat = pair.Key switch
         {
            PluralCategory.Zero => "zero",
            PluralCategory.One => "one",
            PluralCategory.Two => "two",
            PluralCategory.Few => "few",
            PluralCategory.Many => "many",
            _ => "other"
         };

         sb.Append(' ').Append(cat).Append('{').Append(pair.Value).Append('}');
      }

      sb.Append('}');
      return sb.ToString();
   }
}
