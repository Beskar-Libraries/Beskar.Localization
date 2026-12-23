using System.Text;

namespace Beskar.Localization.Generator.Parsing;

internal static class GeneratorLocaleHelper
{
   private static readonly HashSet<string> CSharpKeywords = new(StringComparer.Ordinal)
   {
      "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
      "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
      "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
      "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
      "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
      "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
      "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
      "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
      "void", "volatile", "while"
   };

   public static bool TryCanonicalizeBcp47(
      string? raw,
      out string canonical,
      out string normalized,
      out bool isRightToLeft)
   {
      canonical = string.Empty;
      normalized = string.Empty;
      isRightToLeft = false;

      if (string.IsNullOrEmpty(raw))
      {
         return false;
      }

      var start = 0;
      var end = raw!.Length;

      while (start < end && (raw[start] == ' ' || raw[start] == '\t'))
      {
         start++;
      }

      while (end > start && (raw[end - 1] == ' ' || raw[end - 1] == '\t'))
      {
         end--;
      }

      var trimmedLen = end - start;

      if (trimmedLen <= 0 || trimmedLen > 64)
      {
         return false;
      }

      var trimmed = start == 0 && end == raw.Length ? raw : raw.Substring(start, trimmedLen);
      var parts = trimmed.Split(['-', '_']);

      if (parts.Length == 0 || parts.Length > 8)
      {
         return false;
      }

      var canonicalParts = new string[parts.Length];
      var normalizedParts = new string[parts.Length];
      var inExt = false;
      var inPrivateUse = false;
      var hasScript = false;
      var hasRegion = false;
      var lastWasSingleton = false;
      string? scriptLower = null;

      for (var i = 0; i < parts.Length; i++)
      {
         var part = parts[i];

         if (part.Length == 0 || part.Length > 8 || !IsAsciiAlphaNumeric(part))
         {
            return false;
         }

         var lower = part.ToLowerInvariant();
         normalizedParts[i] = lower;

         if (i == 0)
         {
            if (part.Length is < 2 or > 8 || !IsAsciiLetters(part))
            {
               if (!(part.Length == 1 && lower == "x"))
               {
                  return false;
               }

               inExt = true;
               inPrivateUse = true;
               lastWasSingleton = true;
            }
            else
            {
               lastWasSingleton = false;
            }

            canonicalParts[i] = lower;
         }
         else if (inPrivateUse)
         {
            lastWasSingleton = false;
            canonicalParts[i] = lower;
         }
         else
         {
            if (part.Length == 1 && lastWasSingleton)
            {
               return false;
            }

            lastWasSingleton = part.Length == 1;

            if (!inExt && part.Length == 1)
            {
               inExt = true;

               if (lower == "x")
               {
                  inPrivateUse = true;
               }

               canonicalParts[i] = lower;
            }
            else if (inExt && part.Length == 1)
            {
               if (lower == "x")
               {
                  inPrivateUse = true;
               }

               canonicalParts[i] = lower;
            }
            else if (!inExt && !hasScript && !hasRegion && part.Length == 4 && IsAsciiLetters(part))
            {
               hasScript = true;
               scriptLower = lower;
               canonicalParts[i] = char.ToUpperInvariant(lower[0]) + lower.Substring(1);
            }
            else if (!inExt && !hasRegion && ((part.Length == 2 && IsAsciiLetters(part)) || (part.Length == 3 && IsAsciiDigits(part))))
            {
               hasRegion = true;
               canonicalParts[i] = part.ToUpperInvariant();
            }
            else
            {
               canonicalParts[i] = lower;
            }
         }
      }

      if (lastWasSingleton)
      {
         return false;
      }

      canonical = string.Join("-", canonicalParts);
      normalized = string.Join("-", normalizedParts);
      isRightToLeft = ResolveIsRightToLeft(normalizedParts[0], scriptLower, normalized);
      return true;
   }

   public static bool ResolveIsRightToLeft(string primaryLangLower, string? scriptLower, string fullNormalized)
   {
      if (!string.IsNullOrEmpty(scriptLower))
      {
         return scriptLower is "arab" or "hebr" or "syrc" or "thaa" or "nkoo" or "adlm" or "mand";
      }

      if (fullNormalized is "qps-plocm" or "ar-xb")
      {
         return true;
      }

      return primaryLangLower is "ar" or "he" or "iw" or "fa" or "ur" or "ps" or "sd" or "yi" or "dv" or "ug" or "ckb" or "ku" or "syr" or "nqo";
   }

   public static string GetPrimaryLanguage(string normalizedTag)
   {
      var dash = normalizedTag.IndexOf('-');
      return dash > 0 ? normalizedTag.Substring(0, dash) : normalizedTag;
   }

   public static string? GetParent(string normalizedTag)
   {
      var dash = normalizedTag.LastIndexOf('-');

      if (dash <= 0)
      {
         return null;
      }

      var slice = normalizedTag.Substring(0, dash);

      while (slice.Length > 2 && slice[slice.Length - 2] == '-')
      {
         slice = slice.Substring(0, slice.Length - 2);
      }

      return slice.Length > 1 ? slice : null;
   }

   public static string[] GetRequiredCardinalCategories(string normalizedLocale)
   {
      var lang = GetPrimaryLanguage(normalizedLocale);

      return lang switch
      {
         "zh" or "ja" or "ko" or "vi" or "th" or "id" or "in" or "ms" or "my" or "lo" or "km" or "ka" => ["other"],
         "ar" or "cy" => ["zero", "one", "two", "few", "many", "other"],
         "ga" or "mt" => ["one", "two", "few", "many", "other"],
         "ru" or "uk" or "be" or "pl" or "cs" or "sk" or "lt" => ["one", "few", "many", "other"],
         "sl" or "gd" => ["one", "two", "few", "other"],
         "hr" or "sr" or "bs" or "ro" => ["one", "few", "other"],
         "he" or "iw" => ["one", "two", "other"],
         "lv" => ["zero", "one", "other"],
         _ => ["one", "other"]
      };
   }

   public static string MapGettextPluralIndexToCategory(string normalizedLocale, int index, int totalForms)
   {
      var lang = GetPrimaryLanguage(normalizedLocale);

      if (totalForms <= 1)
      {
         return "other";
      }

      if (lang == "ar" && totalForms >= 6)
      {
         return index switch
         {
            0 => "zero",
            1 => "one",
            2 => "two",
            3 => "few",
            4 => "many",
            _ => "other"
         };
      }

      if (lang is "pl" or "ru" or "uk" or "be" or "cs" or "sk" && totalForms >= 3)
      {
         return index switch
         {
            0 => "one",
            1 => "few",
            2 => "many",
            _ => "other"
         };
      }

      if (lang == "sl" && totalForms >= 4)
      {
         return index switch
         {
            0 => "one",
            1 => "two",
            2 => "few",
            _ => "other"
         };
      }

      if (lang is "hr" or "sr" or "bs" or "ro" && totalForms >= 3)
      {
         return index switch
         {
            0 => "one",
            1 => "few",
            _ => "other"
         };
      }

      if (lang == "ga" && totalForms >= 5)
      {
         return index switch
         {
            0 => "one",
            1 => "two",
            2 => "few",
            3 => "many",
            _ => "other"
         };
      }

      return index == 0 ? "one" : "other";
   }

   public static string ToPascalIdentifier(string raw)
   {
      if (string.IsNullOrWhiteSpace(raw))
      {
         return "Item";
      }

      var sb = new StringBuilder(raw.Length + 4);
      var capitalizeNext = true;

      for (var i = 0; i < raw.Length; i++)
      {
         var ch = raw[i];

         if (!char.IsLetterOrDigit(ch))
         {
            capitalizeNext = true;
            continue;
         }

         if (sb.Length == 0 && char.IsDigit(ch))
         {
            sb.Append('_');
         }

         sb.Append(capitalizeNext ? char.ToUpperInvariant(ch) : ch);
         capitalizeNext = false;
      }

      if (sb.Length == 0)
      {
         return "Item";
      }

      var result = sb.ToString();
      return CSharpKeywords.Contains(result) ? "@" + result : result;
   }

   public static string ToCamelParameterName(string raw)
   {
      var pascal = ToPascalIdentifier(raw);

      if (pascal.StartsWith("@", StringComparison.Ordinal))
      {
         pascal = pascal.Substring(1);
      }

      if (pascal.Length == 0)
      {
         return "arg";
      }

      var camel = char.ToLowerInvariant(pascal[0]) + pascal.Substring(1);

      if (camel is "writer" or "locale" or "escapeMode")
      {
         return camel + "Value";
      }

      return CSharpKeywords.Contains(camel) ? "@" + camel : camel;
   }

   public static string ToLocaleEnumMemberName(string canonicalTag)
   {
      var parts = canonicalTag.Split('-');
      var sb = new StringBuilder(canonicalTag.Length);

      for (var i = 0; i < parts.Length; i++)
      {
         var part = parts[i];

         if (part.Length == 0)
         {
            continue;
         }

         if (sb.Length == 0 && char.IsDigit(part[0]))
         {
            sb.Append('_');
         }

         sb.Append(char.ToUpperInvariant(part[0]));

         for (var j = 1; j < part.Length; j++)
         {
            sb.Append(char.ToLowerInvariant(part[j]));
         }
      }

      var name = sb.Length == 0 ? "Default" : sb.ToString();
      return CSharpKeywords.Contains(name) ? "@" + name : name;
   }

   public static string PseudoLocalizeStatic(string source, bool wrapBrackets = true)
   {
      var sb = new StringBuilder((source.Length * 2) + 12);

      if (wrapBrackets)
      {
         sb.Append("[!! ");
      }

      var braceDepth = 0;
      var inHtml = false;
      var letters = 0;

      for (var i = 0; i < source.Length; i++)
      {
         var ch = source[i];

         if (ch == '{')
         {
            braceDepth++;
            sb.Append(ch);
            continue;
         }

         if (ch == '}' && braceDepth > 0)
         {
            braceDepth--;
            sb.Append(ch);
            continue;
         }

         if (braceDepth > 0)
         {
            sb.Append(ch);
            continue;
         }

         if (ch == '<')
         {
            inHtml = true;
            sb.Append(ch);
            continue;
         }

         if (inHtml)
         {
            sb.Append(ch);

            if (ch == '>')
            {
               inHtml = false;
            }

            continue;
         }

         var mapped = ch switch
         {
            'a' => 'ȧ', 'b' => 'ƀ', 'c' => 'ƈ', 'd' => 'ḓ', 'e' => 'ḗ', 'f' => 'ƒ',
            'g' => 'ɠ', 'h' => 'ħ', 'i' => 'ī', 'j' => 'ĵ', 'k' => 'ķ', 'l' => 'ŀ',
            'm' => 'ḿ', 'n' => 'ƞ', 'o' => 'ō', 'p' => 'ƥ', 'q' => 'ɋ', 'r' => 'ř',
            's' => 'ş', 't' => 'ŧ', 'u' => 'ū', 'v' => 'ṽ', 'w' => 'ŵ', 'x' => 'ẋ',
            'y' => 'ẏ', 'z' => 'ẑ', 'A' => 'Ȧ', 'B' => 'Ɓ', 'C' => 'Ƈ', 'D' => 'Ḓ',
            'E' => 'Ḗ', 'F' => 'Ƒ', 'G' => 'Ɠ', 'H' => 'Ħ', 'I' => 'Ī', 'J' => 'Ĵ',
            'K' => 'Ķ', 'L' => 'Ŀ', 'M' => 'Ḿ', 'N' => 'Ƞ', 'O' => 'Ō', 'P' => 'Ƥ',
            'Q' => 'Ɋ', 'R' => 'Ř', 'S' => 'Ş', 'T' => 'Ŧ', 'U' => 'Ū', 'V' => 'Ṽ',
            'W' => 'Ŵ', 'X' => 'Ẋ', 'Y' => 'Ẏ', 'Z' => 'Ẑ',
            _ => ch
         };

         sb.Append(mapped);

         if (ch is 'a' or 'e' or 'i' or 'o' or 'u' or 'A' or 'E' or 'I' or 'O' or 'U')
         {
            sb.Append(mapped);
         }

         if (char.IsLetter(ch))
         {
            letters++;
         }
      }

      if (wrapBrackets)
      {
         sb.Append(' ');
         var bangs = Math.Max(1, letters / 6);

         for (var i = 0; i < bangs; i++)
         {
            sb.Append('!');
         }

         sb.Append(']');
      }

      return sb.ToString();
   }

   private static bool IsAsciiAlphaNumeric(string text)
   {
      for (var i = 0; i < text.Length; i++)
      {
         var ch = text[i];

         if (!((ch is >= 'a' and <= 'z') || (ch is >= 'A' and <= 'Z') || (ch is >= '0' and <= '9')))
         {
            return false;
         }
      }

      return true;
   }

   private static bool IsAsciiLetters(string text)
   {
      for (var i = 0; i < text.Length; i++)
      {
         var ch = text[i];

         if (!((ch is >= 'a' and <= 'z') || (ch is >= 'A' and <= 'Z')))
         {
            return false;
         }
      }

      return true;
   }

   private static bool IsAsciiDigits(string text)
   {
      for (var i = 0; i < text.Length; i++)
      {
         if (text[i] is < '0' or > '9')
         {
            return false;
         }
      }

      return true;
   }
}
