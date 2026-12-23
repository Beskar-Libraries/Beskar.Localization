using System.Buffers;
using System.Globalization;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Plurals;

namespace Beskar.Localization.Formatting;

/// <summary>
/// Zero-reflection, span-based runtime ICU MessageFormat and typed placeholder formatter writing directly to
/// <see cref="IBufferWriter{T}"/> (<c>char</c> or UTF-8 <c>byte</c>) with bounded recursion depth and output size.
/// </summary>
public static class RuntimeMessageFormatter
{
   private const int MaxDepth = 16;

   /// <summary>Default maximum output expansion length in characters.</summary>
   public const int DefaultMaxOutputLength = 65_536;

   /// <summary>Formats an ICU or placeholder <paramref name="template"/> directly into <paramref name="writer"/>.</summary>
   public static void Format(
      ReadOnlySpan<char> template,
      ReadOnlySpan<char> locale,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      int maxOutputLength = DefaultMaxOutputLength)
   {
      ArgumentNullException.ThrowIfNull(writer);

      if (template.IsEmpty)
      {
         return;
      }

      var culture = LocalizationCultureCache.Get(locale);
      var remainingBudget = Math.Max(64, maxOutputLength);

      FormatRange(
         template,
         locale,
         culture,
         arguments,
         writer,
         escapeMode,
         hasPluralNumber: false,
         pluralNumber: 0,
         pluralNumberIsInt64: false,
         pluralInt64: 0,
         pluralNumberIsDecimal: false,
         pluralDecimal: 0m,
         depth: 0,
         ref remainingBudget);
   }

   /// <summary>Formats an ICU or placeholder <paramref name="template"/> directly as UTF-8 bytes into <paramref name="writer"/>.</summary>
   public static void FormatUtf8(
      ReadOnlySpan<char> template,
      ReadOnlySpan<char> locale,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<byte> writer,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      int maxOutputLength = DefaultMaxOutputLength)
   {
      ArgumentNullException.ThrowIfNull(writer);

      if (template.IsEmpty)
      {
         return;
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         Format(template, locale, arguments, temp, escapeMode, maxOutputLength);
         LocalizationBufferWriter.WriteTextUtf8(writer, temp.WrittenSpan, TextEscapeMode.None);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   /// <summary>Formats an ICU or placeholder <paramref name="template"/> into a string.</summary>
   public static string FormatToString(
      ReadOnlySpan<char> template,
      ReadOnlySpan<char> locale,
      ReadOnlySpan<LocalizationArgument> arguments,
      TextEscapeMode escapeMode = TextEscapeMode.None,
      int maxOutputLength = DefaultMaxOutputLength)
   {
      if (template.IsEmpty)
      {
         return string.Empty;
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         Format(template, locale, arguments, temp, escapeMode, maxOutputLength);
         return new string(temp.WrittenSpan);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private static void FormatRange(
      ReadOnlySpan<char> template,
      ReadOnlySpan<char> locale,
      CultureInfo culture,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      bool hasPluralNumber,
      double pluralNumber,
      bool pluralNumberIsInt64,
      long pluralInt64,
      bool pluralNumberIsDecimal,
      decimal pluralDecimal,
      int depth,
      ref int remainingBudget)
   {
      if (remainingBudget <= 0)
      {
         return;
      }

      if (depth > MaxDepth)
      {
         WriteBoundedLiteral(writer, template, ref remainingBudget);
         return;
      }

      var i = 0;

      while (i < template.Length && remainingBudget > 0)
      {
         var ch = template[i];

         if (ch == '\'')
         {
            if (i + 1 < template.Length && template[i + 1] == '\'')
            {
               WriteBoundedChar(writer, '\'', ref remainingBudget);
               i += 2;
               continue;
            }

            if (i + 1 < template.Length && (template[i + 1] is '{' or '}' or '#'))
            {
               i++;

               while (i < template.Length && remainingBudget > 0)
               {
                  if (template[i] == '\'')
                  {
                     if (i + 1 < template.Length && template[i + 1] == '\'')
                     {
                        WriteBoundedChar(writer, '\'', ref remainingBudget);
                        i += 2;
                        continue;
                     }

                     i++;
                     break;
                  }

                  WriteBoundedChar(writer, template[i], ref remainingBudget);
                  i++;
               }

               continue;
            }

            WriteBoundedChar(writer, '\'', ref remainingBudget);
            i++;
            continue;
         }

         if (ch == '#' && hasPluralNumber)
         {
            if (pluralNumberIsDecimal)
            {
               var format = pluralDecimal.Scale == 0
                  ? "N0".AsSpan()
                  : "G".AsSpan();
               WriteBoundedFormattable(writer, pluralDecimal, format, culture, escapeMode, ref remainingBudget);
            }
            else if (pluralNumberIsInt64)
            {
               WriteBoundedFormattable(writer, pluralInt64, "N0", culture, escapeMode, ref remainingBudget);
            }
            else if (double.IsFinite(pluralNumber) && Math.Truncate(pluralNumber) == pluralNumber && pluralNumber is >= -9223372036854774784.0 and <= 9223372036854774784.0)
            {
               WriteBoundedFormattable(writer, (long)pluralNumber, "N0", culture, escapeMode, ref remainingBudget);
            }
            else
            {
               WriteBoundedFormattable(writer, pluralNumber, "G", culture, escapeMode, ref remainingBudget);
            }

            i++;
            continue;
         }

         if (ch == '{')
         {
            if (i + 1 < template.Length && template[i + 1] == '{')
            {
               WriteBoundedChar(writer, '{', ref remainingBudget);
               i += 2;
               continue;
            }

            var closeIndex = FindMatchingBrace(template, i);

            if (closeIndex < 0)
            {
               WriteBoundedLiteral(writer, template[i..], ref remainingBudget);
               return;
            }

            var expression = template.Slice(i + 1, closeIndex - i - 1);
            EvaluateExpression(
               expression,
               locale,
               culture,
               arguments,
               writer,
               escapeMode,
               hasPluralNumber,
               pluralNumber,
               pluralNumberIsInt64,
               pluralInt64,
               pluralNumberIsDecimal,
               pluralDecimal,
               depth + 1,
               ref remainingBudget);
            i = closeIndex + 1;
            continue;
         }

         if (ch == '}' && i + 1 < template.Length && template[i + 1] == '}')
         {
            WriteBoundedChar(writer, '}', ref remainingBudget);
            i += 2;
            continue;
         }

         var start = i;
         i++;

         while (i < template.Length && template[i] is not ('{' or '}' or '\'' or '#'))
         {
            i++;
         }

         WriteBoundedLiteral(writer, template[start..i], ref remainingBudget);
      }
   }

   private static void EvaluateExpression(
      ReadOnlySpan<char> expression,
      ReadOnlySpan<char> locale,
      CultureInfo culture,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      bool hasPluralNumber,
      double pluralNumber,
      bool pluralNumberIsInt64,
      long pluralInt64,
      bool pluralNumberIsDecimal,
      decimal pluralDecimal,
      int depth,
      ref int remainingBudget)
   {
      var comma = IndexOfTopLevelChar(expression, ',');

      if (comma < 0)
      {
         EvaluateSimplePlaceholder(expression, culture, arguments, writer, escapeMode, ref remainingBudget);
         return;
      }

      var argName = expression[..comma].Trim();
      var afterFirst = expression[(comma + 1)..];
      var secondComma = IndexOfTopLevelChar(afterFirst, ',');
      var kindToken = (secondComma >= 0 ? afterFirst[..secondComma] : afterFirst).Trim();
      var rest = secondComma >= 0 ? afterFirst[(secondComma + 1)..].Trim() : [];

      if (kindToken.Equals("plural", StringComparison.OrdinalIgnoreCase)
         || kindToken.Equals("selectordinal", StringComparison.OrdinalIgnoreCase))
      {
         EvaluatePlural(
            argName,
            kindToken.Equals("selectordinal", StringComparison.OrdinalIgnoreCase),
            rest,
            locale,
            culture,
            arguments,
            writer,
            escapeMode,
            depth,
            ref remainingBudget);
         return;
      }

      if (kindToken.Equals("select", StringComparison.OrdinalIgnoreCase))
      {
         EvaluateSelect(
            argName,
            rest,
            locale,
            culture,
            arguments,
            writer,
            escapeMode,
            hasPluralNumber,
            pluralNumber,
            pluralNumberIsInt64,
            pluralInt64,
            pluralNumberIsDecimal,
            pluralDecimal,
            depth,
            ref remainingBudget);
         return;
      }

      if (TryFindArgument(arguments, argName, out var argument))
      {
         var spec = LocalizationBufferWriter.MapIcuFormatSpecifier(kindToken, rest);
         WriteBoundedArgument(writer, argument, spec, culture, escapeMode, ref remainingBudget);
      }
      else
      {
         WriteUnresolvedPlaceholder(writer, argName, ref remainingBudget);
      }
   }

   private static void EvaluateSimplePlaceholder(
      ReadOnlySpan<char> expression,
      CultureInfo culture,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      ref int remainingBudget)
   {
      var colon = expression.IndexOf(':');
      ReadOnlySpan<char> name;
      ReadOnlySpan<char> format = [];

      if (colon >= 0)
      {
         name = expression[..colon].Trim();
         var remainder = expression[(colon + 1)..].Trim();
         var secondColon = remainder.IndexOf(':');

         if (secondColon >= 0 && IsKnownTypeKeyword(remainder[..secondColon].Trim()))
         {
            format = remainder[(secondColon + 1)..].Trim();
         }
         else if (!IsKnownTypeKeyword(remainder))
         {
            format = remainder;
         }
      }
      else
      {
         name = expression.Trim();
      }

      if (TryFindArgument(arguments, name, out var argument))
      {
         WriteBoundedArgument(writer, argument, format, culture, escapeMode, ref remainingBudget);
      }
      else
      {
         WriteUnresolvedPlaceholder(writer, name, ref remainingBudget);
      }
   }

   private static void EvaluatePlural(
      ReadOnlySpan<char> argName,
      bool isOrdinal,
      ReadOnlySpan<char> body,
      ReadOnlySpan<char> locale,
      CultureInfo culture,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      int depth,
      ref int remainingBudget)
   {
      var offset = 0;
      var cursor = body.TrimStart();

      if (cursor.StartsWith("offset:", StringComparison.OrdinalIgnoreCase))
      {
         cursor = cursor[7..];
         var endOffset = 0;

         while (endOffset < cursor.Length && !char.IsWhiteSpace(cursor[endOffset]))
         {
            endOffset++;
         }

         if (int.TryParse(cursor[..endOffset], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsedOffset))
         {
            offset = parsedOffset;
         }

         cursor = cursor[endOffset..].TrimStart();
      }

      var hasArg = TryFindArgument(arguments, argName, out var argument);
      double rawNumber = 0;
      var isInt64 = false;
      long rawInt64 = 0;
      var isDecimal = false;
      decimal rawDecimal = 0m;

      if (hasArg)
      {
         if (argument.Kind is PlaceholderTypeKind.Int32 or PlaceholderTypeKind.Int64)
         {
            isInt64 = true;
            rawInt64 = argument.Int64Value;
            rawNumber = rawInt64;
         }
         else if (argument.Kind == PlaceholderTypeKind.Decimal)
         {
            isDecimal = true;
            rawDecimal = argument.DecimalValue;
            rawNumber = (double)rawDecimal;
         }
         else
         {
            argument.TryGetDouble(out rawNumber);
         }
      }

      var adjustedNumber = rawNumber - offset;
      var adjustedInt64 = isInt64 ? unchecked(rawInt64 - offset) : 0L;
      var adjustedDecimal = rawDecimal - offset;

      PluralOperands operands;

      if (!hasArg)
      {
         operands = PluralOperands.FromInt32(0);
      }
      else if (offset == 0 && argument.TryGetPluralOperands(out var directOperands))
      {
         operands = directOperands;
      }
      else if (isInt64)
      {
         operands = PluralOperands.FromInt64(adjustedInt64);
      }
      else if (isDecimal)
      {
         operands = PluralOperands.FromDecimal(adjustedDecimal);
      }
      else
      {
         operands = PluralOperands.FromDouble(adjustedNumber);
      }

      var category = isOrdinal
         ? CldrPluralRules.SelectOrdinal(locale, operands)
         : CldrPluralRules.SelectCardinal(locale, operands);

      ReadOnlySpan<char> exactMatch = [];
      var hasExactMatch = false;
      ReadOnlySpan<char> categoryMatch = [];
      var hasCategoryMatch = false;
      ReadOnlySpan<char> otherMatch = [];
      var hasOtherMatch = false;

      var pos = 0;

      while (pos < cursor.Length)
      {
         while (pos < cursor.Length && char.IsWhiteSpace(cursor[pos]))
         {
            pos++;
         }

         if (pos >= cursor.Length)
         {
            break;
         }

         var keyStart = pos;

         while (pos < cursor.Length && cursor[pos] != '{' && !char.IsWhiteSpace(cursor[pos]))
         {
            pos++;
         }

         var branchKey = cursor[keyStart..pos];

         while (pos < cursor.Length && char.IsWhiteSpace(cursor[pos]))
         {
            pos++;
         }

         if (pos >= cursor.Length || cursor[pos] != '{')
         {
            break;
         }

         var braceEnd = FindMatchingBrace(cursor, pos);

         if (braceEnd < 0)
         {
            break;
         }

         var branchContent = cursor.Slice(pos + 1, braceEnd - pos - 1);
         pos = braceEnd + 1;

         if (branchKey.Length > 1 && branchKey[0] == '=')
         {
            var matchedExact = false;

            if (isInt64 && long.TryParse(branchKey[1..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exactLong))
            {
               matchedExact = exactLong == rawInt64;
            }
            else if (isDecimal && decimal.TryParse(branchKey[1..], NumberStyles.Number, CultureInfo.InvariantCulture, out var exactDec))
            {
               matchedExact = exactDec == rawDecimal;
            }
            else if (double.TryParse(branchKey[1..], NumberStyles.Float, CultureInfo.InvariantCulture, out var exactVal))
            {
               matchedExact = exactVal == rawNumber;
            }

            if (matchedExact)
            {
               exactMatch = branchContent;
               hasExactMatch = true;
               break;
            }
         }
         else if (MatchesPluralCategory(branchKey, category))
         {
            categoryMatch = branchContent;
            hasCategoryMatch = true;
         }
         else if (branchKey.Equals("other", StringComparison.OrdinalIgnoreCase))
         {
            otherMatch = branchContent;
            hasOtherMatch = true;
         }
      }

      ReadOnlySpan<char> selected;

      if (hasExactMatch)
      {
         selected = exactMatch;
      }
      else if (hasCategoryMatch)
      {
         selected = categoryMatch;
      }
      else if (hasOtherMatch)
      {
         selected = otherMatch;
      }
      else
      {
         return;
      }

      FormatRange(
         selected,
         locale,
         culture,
         arguments,
         writer,
         escapeMode,
         hasPluralNumber: true,
         pluralNumber: adjustedNumber,
         pluralNumberIsInt64: isInt64,
         pluralInt64: adjustedInt64,
         pluralNumberIsDecimal: isDecimal,
         pluralDecimal: adjustedDecimal,
         depth: depth,
         ref remainingBudget);
   }

   private static void EvaluateSelect(
      ReadOnlySpan<char> argName,
      ReadOnlySpan<char> body,
      ReadOnlySpan<char> locale,
      CultureInfo culture,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer,
      TextEscapeMode escapeMode,
      bool hasPluralNumber,
      double pluralNumber,
      bool pluralNumberIsInt64,
      long pluralInt64,
      bool pluralNumberIsDecimal,
      decimal pluralDecimal,
      int depth,
      ref int remainingBudget)
   {
      ReadOnlySpan<char> selectorValue = [];

      if (TryFindArgument(arguments, argName, out var argument))
      {
         selectorValue = argument.Kind == PlaceholderTypeKind.String
            ? argument.StringValue.AsSpan()
            : argument.Kind == PlaceholderTypeKind.Boolean
               ? (argument.BooleanValue ? "true" : "false")
               : argument.StringValue.AsSpan();
      }

      ReadOnlySpan<char> exactBranch = [];
      var hasExact = false;
      ReadOnlySpan<char> otherBranch = [];
      var hasOther = false;

      var pos = 0;

      while (pos < body.Length)
      {
         while (pos < body.Length && char.IsWhiteSpace(body[pos]))
         {
            pos++;
         }

         if (pos >= body.Length)
         {
            break;
         }

         var keyStart = pos;

         while (pos < body.Length && body[pos] != '{' && !char.IsWhiteSpace(body[pos]))
         {
            pos++;
         }

         var branchKey = body[keyStart..pos];

         while (pos < body.Length && char.IsWhiteSpace(body[pos]))
         {
            pos++;
         }

         if (pos >= body.Length || body[pos] != '{')
         {
            break;
         }

         var braceEnd = FindMatchingBrace(body, pos);

         if (braceEnd < 0)
         {
            break;
         }

         var branchContent = body.Slice(pos + 1, braceEnd - pos - 1);
         pos = braceEnd + 1;

         if (!selectorValue.IsEmpty && branchKey.Equals(selectorValue, StringComparison.OrdinalIgnoreCase))
         {
            exactBranch = branchContent;
            hasExact = true;
            break;
         }

         if (branchKey.Equals("other", StringComparison.OrdinalIgnoreCase))
         {
            otherBranch = branchContent;
            hasOther = true;
         }
      }

      var selected = hasExact ? exactBranch : hasOther ? otherBranch : [];

      if (!selected.IsEmpty)
      {
         FormatRange(
            selected,
            locale,
            culture,
            arguments,
            writer,
            escapeMode,
            hasPluralNumber: hasPluralNumber,
            pluralNumber: pluralNumber,
            pluralNumberIsInt64: pluralNumberIsInt64,
            pluralInt64: pluralInt64,
            pluralNumberIsDecimal: pluralNumberIsDecimal,
            pluralDecimal: pluralDecimal,
            depth: depth,
            ref remainingBudget);
      }
   }

   private static void WriteBoundedFormattable<T>(
      IBufferWriter<char> writer,
      T value,
      ReadOnlySpan<char> format,
      CultureInfo culture,
      TextEscapeMode escapeMode,
      ref int remainingBudget)
      where T : ISpanFormattable
   {
      if (remainingBudget <= 0)
      {
         return;
      }

      if (escapeMode == TextEscapeMode.None)
      {
         Span<char> scratch = stackalloc char[128];

         if (value.TryFormat(scratch, out var written, format, culture))
         {
            WriteBoundedLiteral(writer, scratch[..written], ref remainingBudget);
            return;
         }
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         LocalizationBufferWriter.WriteFormattable(temp, value, format, culture, escapeMode);
         WriteBoundedLiteral(writer, temp.WrittenSpan, ref remainingBudget);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private static void WriteBoundedArgument(
      IBufferWriter<char> writer,
      in LocalizationArgument argument,
      ReadOnlySpan<char> format,
      CultureInfo culture,
      TextEscapeMode escapeMode,
      ref int remainingBudget)
   {
      if (remainingBudget <= 0)
      {
         return;
      }

      if (argument.Kind == PlaceholderTypeKind.String && escapeMode == TextEscapeMode.None)
      {
         WriteBoundedLiteral(writer, argument.StringValue.AsSpan(), ref remainingBudget);
         return;
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         LocalizationBufferWriter.WriteArgument(temp, argument, format, culture, escapeMode);
         WriteBoundedLiteral(writer, temp.WrittenSpan, ref remainingBudget);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private static void WriteBoundedLiteral(IBufferWriter<char> writer, ReadOnlySpan<char> literal, ref int remainingBudget)
   {
      if (literal.IsEmpty || remainingBudget <= 0)
      {
         return;
      }

      var slice = literal.Length <= remainingBudget ? literal : literal[..remainingBudget];
      LocalizationBufferWriter.WriteLiteral(writer, slice);
      remainingBudget -= slice.Length;
   }

   private static void WriteBoundedChar(IBufferWriter<char> writer, char ch, ref int remainingBudget)
   {
      if (remainingBudget <= 0)
      {
         return;
      }

      var dest = writer.GetSpan(1);
      dest[0] = ch;
      writer.Advance(1);
      remainingBudget--;
   }

   private static void WriteUnresolvedPlaceholder(IBufferWriter<char> writer, ReadOnlySpan<char> name, ref int remainingBudget)
   {
      WriteBoundedChar(writer, '{', ref remainingBudget);
      WriteBoundedLiteral(writer, name, ref remainingBudget);
      WriteBoundedChar(writer, '}', ref remainingBudget);
   }

   private static bool MatchesPluralCategory(ReadOnlySpan<char> key, PluralCategory category)
      => category switch
      {
         PluralCategory.Zero => key.Equals("zero", StringComparison.OrdinalIgnoreCase),
         PluralCategory.One => key.Equals("one", StringComparison.OrdinalIgnoreCase),
         PluralCategory.Two => key.Equals("two", StringComparison.OrdinalIgnoreCase),
         PluralCategory.Few => key.Equals("few", StringComparison.OrdinalIgnoreCase),
         PluralCategory.Many => key.Equals("many", StringComparison.OrdinalIgnoreCase),
         _ => key.Equals("other", StringComparison.OrdinalIgnoreCase)
      };

   private static bool IsKnownTypeKeyword(ReadOnlySpan<char> token)
      => token.Equals("string", StringComparison.OrdinalIgnoreCase)
         || token.Equals("int", StringComparison.OrdinalIgnoreCase)
         || token.Equals("int32", StringComparison.OrdinalIgnoreCase)
         || token.Equals("long", StringComparison.OrdinalIgnoreCase)
         || token.Equals("int64", StringComparison.OrdinalIgnoreCase)
         || token.Equals("double", StringComparison.OrdinalIgnoreCase)
         || token.Equals("decimal", StringComparison.OrdinalIgnoreCase)
         || token.Equals("datetime", StringComparison.OrdinalIgnoreCase)
         || token.Equals("datetimeoffset", StringComparison.OrdinalIgnoreCase)
         || token.Equals("dateonly", StringComparison.OrdinalIgnoreCase)
         || token.Equals("timeonly", StringComparison.OrdinalIgnoreCase)
         || token.Equals("guid", StringComparison.OrdinalIgnoreCase)
         || token.Equals("bool", StringComparison.OrdinalIgnoreCase)
         || token.Equals("boolean", StringComparison.OrdinalIgnoreCase);

   private static bool TryFindArgument(
      ReadOnlySpan<LocalizationArgument> arguments,
      ReadOnlySpan<char> name,
      out LocalizationArgument argument)
   {
      for (var i = 0; i < arguments.Length; i++)
      {
         if (arguments[i].Name.AsSpan().Equals(name, StringComparison.Ordinal))
         {
            argument = arguments[i];
            return true;
         }
      }

      for (var i = 0; i < arguments.Length; i++)
      {
         if (arguments[i].Name.AsSpan().Equals(name, StringComparison.OrdinalIgnoreCase))
         {
            argument = arguments[i];
            return true;
         }
      }

      argument = default;
      return false;
   }

   private static int FindMatchingBrace(ReadOnlySpan<char> span, int openIndex)
   {
      var depth = 0;
      var inQuote = false;

      for (var i = openIndex; i < span.Length; i++)
      {
         var ch = span[i];

         if (ch == '\'')
         {
            if (i + 1 < span.Length && span[i + 1] == '\'')
            {
               i++;
               continue;
            }

            if (inQuote)
            {
               inQuote = false;
               continue;
            }

            if (i + 1 < span.Length && (span[i + 1] is '{' or '}' or '#'))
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

   private static int IndexOfTopLevelChar(ReadOnlySpan<char> span, char target)
   {
      var depth = 0;

      for (var i = 0; i < span.Length; i++)
      {
         var ch = span[i];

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
