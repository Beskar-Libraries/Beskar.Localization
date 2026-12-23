using System.Globalization;
using System.Text;
using Beskar.Localization.Generator.Helpers.Memory;
using Beskar.Localization.Generator.Models;

namespace Beskar.Localization.Generator.Parsing;

internal static class MessageTemplateParser
{
   private const int MaxDepth = 16;

   private static readonly char[] PlainLiteralStopChars = ['{', '}', '\''];
   private static readonly char[] PluralLiteralStopChars = ['{', '}', '\'', '#'];

   public static bool TryParse(
      string template,
      IReadOnlyDictionary<string, PlaceholderParameterType>? parameterHints,
      out SequenceArray<MessageNodeSpec> nodes,
      out string? errorMessage)
   {
      if (template.Length == 0)
      {
         nodes = [];
         errorMessage = null;
         return true;
      }

      if (template.IndexOfAny(PlainLiteralStopChars) < 0)
      {
         nodes = new SequenceArray<MessageNodeSpec>([new MessageNodeSpec(MessageNodeKind.Literal, template, null, PlaceholderParameterType.String, 0, [])]);
         errorMessage = null;
         return true;
      }

      var list = new List<MessageNodeSpec>();

      if (!TryParseSegment(template, 0, template.Length, inPlural: false, depth: 0, parameterHints, list, out errorMessage))
      {
         nodes = [];
         return false;
      }

      nodes = new SequenceArray<MessageNodeSpec>(list.ToArray());
      errorMessage = null;
      return true;
   }

   public static bool TryParseTypeKeyword(string keyword, out PlaceholderParameterType type)
   {
      switch (keyword.Trim().ToLowerInvariant())
      {
         case "string":
         case "text":
            type = PlaceholderParameterType.String;
            return true;

         case "int":
         case "int32":
            type = PlaceholderParameterType.Int32;
            return true;

         case "long":
         case "int64":
            type = PlaceholderParameterType.Int64;
            return true;

         case "double":
         case "float":
            type = PlaceholderParameterType.Double;
            return true;

         case "decimal":
         case "money":
         case "currency":
            type = PlaceholderParameterType.Decimal;
            return true;

         case "datetime":
            type = PlaceholderParameterType.DateTime;
            return true;

         case "datetimeoffset":
            type = PlaceholderParameterType.DateTimeOffset;
            return true;

         case "dateonly":
            type = PlaceholderParameterType.DateOnly;
            return true;

         case "timeonly":
            type = PlaceholderParameterType.TimeOnly;
            return true;

         case "guid":
            type = PlaceholderParameterType.Guid;
            return true;

         case "bool":
         case "boolean":
            type = PlaceholderParameterType.Boolean;
            return true;

         default:
            type = PlaceholderParameterType.String;
            return false;
      }
   }

   private static bool TryParseSegment(
      string text,
      int start,
      int end,
      bool inPlural,
      int depth,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      List<MessageNodeSpec> output,
      out string? errorMessage)
   {
      if (depth > MaxDepth)
      {
         errorMessage = $"Message template exceeds maximum nesting depth ({MaxDepth}).";
         return false;
      }

      var segmentLength = end - start;

      if (segmentLength <= 0)
      {
         errorMessage = null;
         return true;
      }

      var stopChars = inPlural ? PluralLiteralStopChars : PlainLiteralStopChars;

      if (text.IndexOfAny(stopChars, start, segmentLength) < 0)
      {
         var literal = start == 0 && end == text.Length ? text : text.Substring(start, segmentLength);
         output.Add(new MessageNodeSpec(MessageNodeKind.Literal, literal, null, PlaceholderParameterType.String, 0, []));
         errorMessage = null;
         return true;
      }

      var literalBuilder = new StringBuilder();
      var i = start;

      while (i < end)
      {
         var ch = text[i];

         if (ch == '\'')
         {
            if (i + 1 < end && text[i + 1] == '\'')
            {
               literalBuilder.Append('\'');
               i += 2;
               continue;
            }

            if (i + 1 < end && (text[i + 1] is '{' or '}' || (inPlural && text[i + 1] == '#')))
            {
               i++;
               var closed = false;

               while (i < end)
               {
                  if (text[i] == '\'')
                  {
                     if (i + 1 < end && text[i + 1] == '\'')
                     {
                        literalBuilder.Append('\'');
                        i += 2;
                        continue;
                     }

                     i++;
                     closed = true;
                     break;
                  }

                  literalBuilder.Append(text[i]);
                  i++;
               }

               if (!closed)
               {
                  errorMessage = "Unterminated quoted literal in message template.";
                  return false;
               }

               continue;
            }

            literalBuilder.Append('\'');
            i++;
            continue;
         }

         if (ch == '#' && inPlural)
         {
            FlushLiteral(literalBuilder, output);
            output.Add(new MessageNodeSpec(MessageNodeKind.PluralHash, "#", null, PlaceholderParameterType.Int32, 0, []));
            i++;
            continue;
         }

         if (ch == '{')
         {
            if (i + 1 < end && text[i + 1] == '{')
            {
               literalBuilder.Append('{');
               i += 2;
               continue;
            }

            FlushLiteral(literalBuilder, output);

            var closeIdx = FindMatchingBrace(text, i, end);

            if (closeIdx < 0)
            {
               errorMessage = $"Unclosed '{{' at position {i}.";
               return false;
            }

            var expr = text.Substring(i + 1, closeIdx - i - 1);

            if (!TryParseExpression(expr, inPlural, depth + 1, hints, out var node, out errorMessage))
            {
               return false;
            }

            output.Add(node);
            i = closeIdx + 1;
            continue;
         }

         if (ch == '}')
         {
            if (i + 1 < end && text[i + 1] == '}')
            {
               literalBuilder.Append('}');
               i += 2;
               continue;
            }

            errorMessage = $"Unmatched '}}' at position {i}.";
            return false;
         }

         literalBuilder.Append(ch);
         i++;
      }

      FlushLiteral(literalBuilder, output);
      errorMessage = null;
      return true;
   }

   private static bool TryParseExpression(
      string expression,
      bool inPlural,
      int depth,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      out MessageNodeSpec node,
      out string? errorMessage)
   {
      node = default!;
      var trimmed = expression.Trim();

      if (trimmed.Length == 0)
      {
         errorMessage = "Empty placeholder '{}' is not allowed.";
         return false;
      }

      var comma = IndexOfTopLevelChar(trimmed, ',');

      if (comma < 0)
      {
         return TryParseSimplePlaceholder(trimmed, hints, out node, out errorMessage);
      }

      var argName = trimmed.Substring(0, comma).Trim();

      if (!IsValidPlaceholderName(argName))
      {
         errorMessage = $"Invalid placeholder name '{argName}'.";
         return false;
      }

      var afterFirst = trimmed.Substring(comma + 1);
      var secondComma = IndexOfTopLevelChar(afterFirst, ',');
      var icuKind = (secondComma >= 0 ? afterFirst.Substring(0, secondComma) : afterFirst).Trim();
      var icuBody = secondComma >= 0 ? afterFirst.Substring(secondComma + 1).Trim() : string.Empty;

      if (icuKind.Equals("plural", StringComparison.OrdinalIgnoreCase)
         || icuKind.Equals("selectordinal", StringComparison.OrdinalIgnoreCase))
      {
         var isOrdinal = icuKind.Equals("selectordinal", StringComparison.OrdinalIgnoreCase);
         return TryParsePluralOrOrdinal(argName, isOrdinal, icuBody, depth, hints, out node, out errorMessage);
      }

      if (icuKind.Equals("select", StringComparison.OrdinalIgnoreCase))
      {
         return TryParseSelect(argName, icuBody, inPlural, depth, hints, out node, out errorMessage);
      }

      if (icuKind.Equals("number", StringComparison.OrdinalIgnoreCase))
      {
         var inferred = ResolveHint(argName, hints, InferNumberType(icuBody));
         var fmt = MapIcuFormat("number", icuBody);
         node = new MessageNodeSpec(MessageNodeKind.Placeholder, argName, fmt, inferred, 0, []);
         errorMessage = null;
         return true;
      }

      if (icuKind.Equals("date", StringComparison.OrdinalIgnoreCase))
      {
         var inferred = ResolveHint(argName, hints, PlaceholderParameterType.DateTimeOffset);
         var fmt = MapIcuFormat("date", icuBody);
         node = new MessageNodeSpec(MessageNodeKind.Placeholder, argName, fmt, inferred, 0, []);
         errorMessage = null;
         return true;
      }

      if (icuKind.Equals("time", StringComparison.OrdinalIgnoreCase))
      {
         var inferred = ResolveHint(argName, hints, PlaceholderParameterType.DateTimeOffset);
         var fmt = MapIcuFormat("time", icuBody);
         node = new MessageNodeSpec(MessageNodeKind.Placeholder, argName, fmt, inferred, 0, []);
         errorMessage = null;
         return true;
      }

      errorMessage = $"Unsupported ICU format type '{icuKind}' for placeholder '{argName}'.";
      return false;
   }

   private static bool TryParseSimplePlaceholder(
      string expr,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      out MessageNodeSpec node,
      out string? errorMessage)
   {
      node = default!;
      var colon = expr.IndexOf(':');
      string name;
      PlaceholderParameterType type;
      string? format = null;

      if (colon < 0)
      {
         name = expr;
         type = ResolveHint(name, hints, PlaceholderParameterType.String);
      }
      else
      {
         name = expr.Substring(0, colon).Trim();
         var remainder = expr.Substring(colon + 1).Trim();
         var secondColon = remainder.IndexOf(':');

         if (secondColon >= 0 && TryParseTypeKeyword(remainder.Substring(0, secondColon).Trim(), out var explicitType))
         {
            type = explicitType;
            format = remainder.Substring(secondColon + 1).Trim();
         }
         else if (TryParseTypeKeyword(remainder, out var parsedType))
         {
            type = parsedType;
         }
         else
         {
            format = remainder;
            type = ResolveHint(name, hints, InferTypeFromFormat(remainder));
         }
      }

      if (!IsValidPlaceholderName(name))
      {
         errorMessage = $"Invalid placeholder name '{name}'.";
         return false;
      }

      node = new MessageNodeSpec(MessageNodeKind.Placeholder, name, string.IsNullOrEmpty(format) ? null : format, type, 0, []);
      errorMessage = null;
      return true;
   }

   private static bool TryParsePluralOrOrdinal(
      string argName,
      bool isOrdinal,
      string body,
      int depth,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      out MessageNodeSpec node,
      out string? errorMessage)
   {
      node = default!;
      var cursor = 0;
      var offset = 0;

      SkipSpaces(body, ref cursor);

      if (cursor + 7 <= body.Length && body.Substring(cursor, 7).Equals("offset:", StringComparison.OrdinalIgnoreCase))
      {
         if (isOrdinal)
         {
            errorMessage = $"Offset is not valid in selectordinal for '{argName}'.";
            return false;
         }

         cursor += 7;
         var numStart = cursor;

         while (cursor < body.Length && !char.IsWhiteSpace(body[cursor]))
         {
            cursor++;
         }

         var offsetToken = body.Substring(numStart, cursor - numStart);

         if (!int.TryParse(offsetToken, NumberStyles.None, CultureInfo.InvariantCulture, out offset) || offset < 0)
         {
            errorMessage = $"Invalid plural offset '{offsetToken}' for '{argName}'.";
            return false;
         }

         SkipSpaces(body, ref cursor);
      }

      var branches = new List<MessageBranchSpec>();
      var seenSelectors = new HashSet<string>(StringComparer.Ordinal);
      var hasOther = false;

      while (cursor < body.Length)
      {
         SkipSpaces(body, ref cursor);

         if (cursor >= body.Length)
         {
            break;
         }

         var keyStart = cursor;

         while (cursor < body.Length && body[cursor] != '{' && !char.IsWhiteSpace(body[cursor]))
         {
            cursor++;
         }

         var selector = body.Substring(keyStart, cursor - keyStart);

         if (selector.Length == 0)
         {
            errorMessage = $"Expected plural branch selector in '{argName}'.";
            return false;
         }

         SkipSpaces(body, ref cursor);

         if (cursor >= body.Length || body[cursor] != '{')
         {
            errorMessage = $"Expected '{{' after plural branch selector '{selector}' in '{argName}'.";
            return false;
         }

         var closeIdx = FindMatchingBrace(body, cursor, body.Length);

         if (closeIdx < 0)
         {
            errorMessage = $"Unclosed '{{' in plural branch '{selector}' of '{argName}'.";
            return false;
         }

         var isExact = false;
         long exactValue = 0;
         string normalizedSelector;

         if (selector[0] == '=')
         {
            var numText = selector.Substring(1);

            if (!long.TryParse(numText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exactValue))
            {
               errorMessage = $"Invalid exact numeric selector '{selector}' in '{argName}'.";
               return false;
            }

            isExact = true;
            normalizedSelector = "=" + exactValue.ToString(CultureInfo.InvariantCulture);
         }
         else
         {
            normalizedSelector = selector.ToLowerInvariant();

            if (normalizedSelector is not ("zero" or "one" or "two" or "few" or "many" or "other"))
            {
               errorMessage = $"Unknown CLDR plural category '{selector}' in '{argName}'. Expected zero, one, two, few, many, other, or =N.";
               return false;
            }

            if (normalizedSelector == "other")
            {
               hasOther = true;
            }
         }

         if (!seenSelectors.Add(normalizedSelector))
         {
            errorMessage = $"Duplicate plural branch selector '{selector}' in '{argName}'.";
            return false;
         }

         var children = new List<MessageNodeSpec>();

         if (!TryParseSegment(body, cursor + 1, closeIdx, inPlural: true, depth + 1, hints, children, out errorMessage))
         {
            return false;
         }

         branches.Add(new MessageBranchSpec(normalizedSelector, isExact, exactValue, new SequenceArray<MessageNodeSpec>(children.ToArray())));
         cursor = closeIdx + 1;
      }

      if (!hasOther)
      {
         errorMessage = $"Plural block for '{argName}' must define an 'other' branch.";
         return false;
      }

      var paramType = ResolveHint(argName, hints, PlaceholderParameterType.Int32);

      if (paramType is not (PlaceholderParameterType.Int32 or PlaceholderParameterType.Int64 or PlaceholderParameterType.Decimal or PlaceholderParameterType.Double))
      {
         paramType = PlaceholderParameterType.Int32;
      }

      node = new MessageNodeSpec(
         isOrdinal ? MessageNodeKind.SelectOrdinal : MessageNodeKind.Plural,
         argName,
         null,
         paramType,
         offset,
         new SequenceArray<MessageBranchSpec>(branches.ToArray()));

      errorMessage = null;
      return true;
   }

   private static bool TryParseSelect(
      string argName,
      string body,
      bool inPlural,
      int depth,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      out MessageNodeSpec node,
      out string? errorMessage)
   {
      node = default!;
      var cursor = 0;
      var branches = new List<MessageBranchSpec>();
      var seenSelectors = new HashSet<string>(StringComparer.Ordinal);
      var hasOther = false;

      while (cursor < body.Length)
      {
         SkipSpaces(body, ref cursor);

         if (cursor >= body.Length)
         {
            break;
         }

         var keyStart = cursor;

         while (cursor < body.Length && body[cursor] != '{' && !char.IsWhiteSpace(body[cursor]))
         {
            cursor++;
         }

         var selector = body.Substring(keyStart, cursor - keyStart);

         if (selector.Length == 0)
         {
            errorMessage = $"Expected select branch key in '{argName}'.";
            return false;
         }

         SkipSpaces(body, ref cursor);

         if (cursor >= body.Length || body[cursor] != '{')
         {
            errorMessage = $"Expected '{{' after select key '{selector}' in '{argName}'.";
            return false;
         }

         var closeIdx = FindMatchingBrace(body, cursor, body.Length);

         if (closeIdx < 0)
         {
            errorMessage = $"Unclosed '{{' in select branch '{selector}' of '{argName}'.";
            return false;
         }

         if (selector.Equals("other", StringComparison.OrdinalIgnoreCase))
         {
            hasOther = true;
         }

         if (!seenSelectors.Add(selector))
         {
            errorMessage = $"Duplicate select branch '{selector}' in '{argName}'.";
            return false;
         }

         var children = new List<MessageNodeSpec>();

         if (!TryParseSegment(body, cursor + 1, closeIdx, inPlural: inPlural, depth + 1, hints, children, out errorMessage))
         {
            return false;
         }

         branches.Add(new MessageBranchSpec(selector, false, 0, new SequenceArray<MessageNodeSpec>(children.ToArray())));
         cursor = closeIdx + 1;
      }

      if (!hasOther)
      {
         errorMessage = $"Select block for '{argName}' must define an 'other' branch.";
         return false;
      }

      node = new MessageNodeSpec(
         MessageNodeKind.Select,
         argName,
         null,
         PlaceholderParameterType.String,
         0,
         new SequenceArray<MessageBranchSpec>(branches.ToArray()));

      errorMessage = null;
      return true;
   }

   private static PlaceholderParameterType InferNumberType(string style)
   {
      var s = style.Trim();

      if (s.Equals("currency", StringComparison.OrdinalIgnoreCase))
      {
         return PlaceholderParameterType.Decimal;
      }

      if (s.Equals("integer", StringComparison.OrdinalIgnoreCase))
      {
         return PlaceholderParameterType.Int64;
      }

      return PlaceholderParameterType.Double;
   }

   private static PlaceholderParameterType InferTypeFromFormat(string format)
   {
      if (format.Length == 0)
      {
         return PlaceholderParameterType.String;
      }

      var c = format[0];

      if (c is 'C' or 'c')
      {
         return PlaceholderParameterType.Decimal;
      }

      if (c is 'N' or 'n' or 'F' or 'f' or 'P' or 'p' or 'E' or 'e' or 'G' or 'g')
      {
         return PlaceholderParameterType.Double;
      }

      if (c is 'D' or 'd' or 'X' or 'x')
      {
         if (format.Length == 1 || char.IsDigit(format[1]))
         {
            return PlaceholderParameterType.Int32;
         }
      }

      if (format.IndexOf("yyyy", StringComparison.Ordinal) >= 0
         || format.IndexOf("HH", StringComparison.Ordinal) >= 0
         || format.Equals("O", StringComparison.Ordinal)
         || format.Equals("o", StringComparison.Ordinal)
         || format.Equals("R", StringComparison.Ordinal)
         || format.Equals("s", StringComparison.Ordinal))
      {
         return PlaceholderParameterType.DateTimeOffset;
      }

      return PlaceholderParameterType.String;
   }

   private static string MapIcuFormat(string icuType, string style)
   {
      var s = style.Trim();

      if (icuType == "number")
      {
         if (s.Length == 0)
         {
            return "N";
         }

         if (s.Equals("currency", StringComparison.OrdinalIgnoreCase))
         {
            return "C";
         }

         if (s.Equals("percent", StringComparison.OrdinalIgnoreCase))
         {
            return "P0";
         }

         if (s.Equals("integer", StringComparison.OrdinalIgnoreCase))
         {
            return "N0";
         }

         return s.StartsWith("::", StringComparison.Ordinal) ? s.Substring(2).Trim() : s;
      }

      if (icuType == "date")
      {
         if (s.Length == 0 || s.Equals("short", StringComparison.OrdinalIgnoreCase) || s.Equals("medium", StringComparison.OrdinalIgnoreCase))
         {
            return "d";
         }

         if (s.Equals("long", StringComparison.OrdinalIgnoreCase) || s.Equals("full", StringComparison.OrdinalIgnoreCase))
         {
            return "D";
         }

         return s;
      }

      if (icuType == "time")
      {
         if (s.Length == 0 || s.Equals("short", StringComparison.OrdinalIgnoreCase))
         {
            return "t";
         }

         if (s.Equals("medium", StringComparison.OrdinalIgnoreCase)
            || s.Equals("long", StringComparison.OrdinalIgnoreCase)
            || s.Equals("full", StringComparison.OrdinalIgnoreCase))
         {
            return "T";
         }

         return s;
      }

      return s;
   }

   private static PlaceholderParameterType ResolveHint(
      string argName,
      IReadOnlyDictionary<string, PlaceholderParameterType>? hints,
      PlaceholderParameterType fallback)
      => hints is not null && hints.TryGetValue(argName, out var hinted) ? hinted : fallback;

   private static bool IsValidPlaceholderName(string name)
   {
      if (name.Length == 0)
      {
         return false;
      }

      for (var i = 0; i < name.Length; i++)
      {
         var ch = name[i];

         if (!(char.IsLetterOrDigit(ch) || ch == '_'))
         {
            return false;
         }
      }

      return true;
   }

   private static void FlushLiteral(StringBuilder sb, List<MessageNodeSpec> output)
   {
      if (sb.Length == 0)
      {
         return;
      }

      output.Add(new MessageNodeSpec(MessageNodeKind.Literal, sb.ToString(), null, PlaceholderParameterType.String, 0, []));
      sb.Clear();
   }

   private static void SkipSpaces(string s, ref int pos)
   {
      while (pos < s.Length && char.IsWhiteSpace(s[pos]))
      {
         pos++;
      }
   }

   private static int FindMatchingBrace(string text, int openIndex, int end)
   {
      var depth = 0;
      var inQuote = false;

      for (var i = openIndex; i < end; i++)
      {
         var ch = text[i];

         if (ch == '\'')
         {
            if (i + 1 < end && text[i + 1] == '\'')
            {
               i++;
               continue;
            }

            if (inQuote)
            {
               inQuote = false;
               continue;
            }

            if (i + 1 < end && (text[i + 1] is '{' or '}' or '#'))
            {
               inQuote = true;
               continue;
            }
         }

         if (inQuote)
         {
            continue;
         }

         if (ch == '{')
         {
            depth++;
         }
         else if (ch == '}')
         {
            depth--;

            if (depth == 0)
            {
               return i;
            }
         }
      }

      return -1;
   }

   private static int IndexOfTopLevelChar(string s, char target)
   {
      var depth = 0;

      for (var i = 0; i < s.Length; i++)
      {
         var ch = s[i];

         if (ch == '{')
         {
            depth++;
         }
         else if (ch == '}' && depth > 0)
         {
            depth--;
         }
         else if (ch == target && depth == 0)
         {
            return i;
         }
      }

      return -1;
   }
}
