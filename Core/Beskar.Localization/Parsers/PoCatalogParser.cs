using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Plurals;

namespace Beskar.Localization.Parsers;

/// <summary>
/// Zero-reflection, span-based runtime GNU Gettext Portable Object (<c>.po</c>) parser supporting
/// <c>msgctxt</c>, <c>msgid</c>, <c>msgid_plural</c>, <c>msgstr</c>, <c>msgstr[N]</c>, multi-line strings,
/// translator comments, and <c>#, fuzzy</c> flags.
/// </summary>
public static class PoCatalogParser
{
   /// <summary>Parses GNU Gettext <c>.po</c> text into catalog entries mapped to CLDR plural categories for <paramref name="locale"/>.</summary>
   public static IReadOnlyDictionary<string, CatalogEntryRecord> Parse(
      ReadOnlySpan<char> poContent,
      ReadOnlySpan<char> locale,
      out string? headerLanguage)
   {
      headerLanguage = null;
      var entries = new Dictionary<string, CatalogEntryRecord>(StringComparer.Ordinal);

      string? msgCtxt = null;
      string? msgId = null;
      string? msgIdPlural = null;
      string? msgStr = null;
      Dictionary<int, string>? msgStrPlurals = null;
      StringBuilder? commentBuilder = null;
      var isFuzzy = false;
      var activeField = ActiveField.None;
      var activePluralIndex = -1;

      var remaining = poContent;

      while (!remaining.IsEmpty)
      {
         var nl = remaining.IndexOf('\n');
         ReadOnlySpan<char> rawLine;

         if (nl >= 0)
         {
            rawLine = remaining[..nl];
            remaining = remaining[(nl + 1)..];
         }
         else
         {
            rawLine = remaining;
            remaining = [];
         }

         if (!rawLine.IsEmpty && rawLine[^1] == '\r')
         {
            rawLine = rawLine[..^1];
         }

         var line = rawLine.Trim();

         if (line.IsEmpty)
         {
            FlushEntry(
               entries,
               locale,
               ref headerLanguage,
               ref msgCtxt,
               ref msgId,
               ref msgIdPlural,
               ref msgStr,
               ref msgStrPlurals,
               ref commentBuilder,
               ref isFuzzy,
               ref activeField,
               ref activePluralIndex);
            continue;
         }

         if (line[0] == '#')
         {
            if (line.Length >= 2 && line[1] == ',')
            {
               if (line[2..].IndexOf("fuzzy", StringComparison.OrdinalIgnoreCase) >= 0)
               {
                  isFuzzy = true;
               }
            }
            else if (line.Length >= 2 && line[1] == '.')
            {
               commentBuilder ??= new StringBuilder();

               if (commentBuilder.Length > 0)
               {
                  commentBuilder.Append(' ');
               }

               commentBuilder.Append(line[2..].Trim());
            }

            continue;
         }

         if (line[0] == '"')
         {
            var chunk = UnescapePoString(line);

            switch (activeField)
            {
               case ActiveField.MsgCtxt:
                  msgCtxt = (msgCtxt ?? string.Empty) + chunk;
                  break;

               case ActiveField.MsgId:
                  msgId = (msgId ?? string.Empty) + chunk;
                  break;

               case ActiveField.MsgIdPlural:
                  msgIdPlural = (msgIdPlural ?? string.Empty) + chunk;
                  break;

               case ActiveField.MsgStr:
                  msgStr = (msgStr ?? string.Empty) + chunk;
                  break;

               case ActiveField.MsgStrPlural when msgStrPlurals is not null && activePluralIndex >= 0:
                  msgStrPlurals[activePluralIndex] = (msgStrPlurals.TryGetValue(activePluralIndex, out var prev) ? prev : string.Empty) + chunk;
                  break;
            }

            continue;
         }

         if (IsPoDirective(line, "msgctxt"))
         {
            if (msgId is not null && (msgStr is not null || msgStrPlurals is not null))
            {
               FlushEntry(
                  entries,
                  locale,
                  ref headerLanguage,
                  ref msgCtxt,
                  ref msgId,
                  ref msgIdPlural,
                  ref msgStr,
                  ref msgStrPlurals,
                  ref commentBuilder,
                  ref isFuzzy,
                  ref activeField,
                  ref activePluralIndex);
            }

            activeField = ActiveField.MsgCtxt;
            msgCtxt = UnescapePoString(line[7..].Trim());
            continue;
         }

         if (IsPoDirective(line, "msgid_plural"))
         {
            activeField = ActiveField.MsgIdPlural;
            msgIdPlural = UnescapePoString(line[12..].Trim());
            continue;
         }

         if (IsPoDirective(line, "msgid"))
         {
            if (msgId is not null && (msgStr is not null || msgStrPlurals is not null))
            {
               FlushEntry(
                  entries,
                  locale,
                  ref headerLanguage,
                  ref msgCtxt,
                  ref msgId,
                  ref msgIdPlural,
                  ref msgStr,
                  ref msgStrPlurals,
                  ref commentBuilder,
                  ref isFuzzy,
                  ref activeField,
                  ref activePluralIndex);
            }

            activeField = ActiveField.MsgId;
            msgId = UnescapePoString(line[5..].Trim());
            continue;
         }

         if (line.StartsWith("msgstr[", StringComparison.Ordinal))
         {
            var closeBracket = line.IndexOf(']');

            if (closeBracket > 7
               && int.TryParse(line.Slice(7, closeBracket - 7), NumberStyles.None, CultureInfo.InvariantCulture, out var slot))
            {
               msgStrPlurals ??= new Dictionary<int, string>();
               activeField = ActiveField.MsgStrPlural;
               activePluralIndex = slot;
               msgStrPlurals[slot] = UnescapePoString(line[(closeBracket + 1)..].Trim());
            }

            continue;
         }

         if (IsPoDirective(line, "msgstr"))
         {
            activeField = ActiveField.MsgStr;
            msgStr = UnescapePoString(line[6..].Trim());
         }
      }

      FlushEntry(
         entries,
         locale,
         ref headerLanguage,
         ref msgCtxt,
         ref msgId,
         ref msgIdPlural,
         ref msgStr,
         ref msgStrPlurals,
         ref commentBuilder,
         ref isFuzzy,
         ref activeField,
         ref activePluralIndex);

      return entries;
   }

   private static void FlushEntry(
      Dictionary<string, CatalogEntryRecord> entries,
      ReadOnlySpan<char> locale,
      ref string? headerLanguage,
      ref string? msgCtxt,
      ref string? msgId,
      ref string? msgIdPlural,
      ref string? msgStr,
      ref Dictionary<int, string>? msgStrPlurals,
      ref StringBuilder? commentBuilder,
      ref bool isFuzzy,
      ref ActiveField activeField,
      ref int activePluralIndex)
   {
      if (msgId is not null)
      {
         if (msgId.Length == 0 && msgCtxt is null)
         {
            if (!string.IsNullOrEmpty(msgStr))
            {
               headerLanguage = ExtractHeaderLanguage(msgStr.AsSpan());
            }
         }
         else
         {
            var key = string.IsNullOrEmpty(msgCtxt) ? msgId : string.Concat(msgCtxt, ".", msgId);
            var description = commentBuilder is { Length: > 0 } ? commentBuilder.ToString() : null;
            var effectiveLocale = !locale.IsEmpty ? locale : (headerLanguage ?? "en").AsSpan();

            if (msgStrPlurals is { Count: > 0 })
            {
               var mappedPlurals = new Dictionary<PluralCategory, string>();
               var totalForms = msgStrPlurals.Count;
               var slots = new int[totalForms];
               var slotIndex = 0;

               foreach (var slotKey in msgStrPlurals.Keys)
               {
                  slots[slotIndex++] = slotKey;
               }

               Array.Sort(slots);

               for (var s = 0; s < slots.Length; s++)
               {
                  var slotKey = slots[s];
                  var category = CldrPluralRules.MapGettextPluralIndex(effectiveLocale, slotKey, totalForms);
                  mappedPlurals[category] = msgStrPlurals[slotKey];
               }

               var icuTemplate = BuildIcuPlural(mappedPlurals);
               entries[key] = new CatalogEntryRecord(key, icuTemplate, description, isFuzzy, mappedPlurals);
            }
            else
            {
               entries[key] = new CatalogEntryRecord(key, msgStr ?? string.Empty, description, isFuzzy);
            }
         }
      }

      msgCtxt = null;
      msgId = null;
      msgIdPlural = null;
      msgStr = null;
      msgStrPlurals = null;
      commentBuilder = null;
      isFuzzy = false;
      activeField = ActiveField.None;
      activePluralIndex = -1;
   }

   private static string BuildIcuPlural(Dictionary<PluralCategory, string> mappedPlurals)
   {
      var sb = new StringBuilder();
      sb.Append("{count, plural,");

      foreach (var pair in mappedPlurals)
      {
         var name = pair.Key switch
         {
            PluralCategory.Zero => "zero",
            PluralCategory.One => "one",
            PluralCategory.Two => "two",
            PluralCategory.Few => "few",
            PluralCategory.Many => "many",
            _ => "other"
         };

         sb.Append(' ').Append(name).Append('{').Append(pair.Value).Append('}');
      }

      if (!mappedPlurals.ContainsKey(PluralCategory.Other))
      {
         var fallback = mappedPlurals.Values.FirstOrDefault() ?? string.Empty;
         sb.Append(" other{").Append(fallback).Append('}');
      }

      sb.Append('}');
      return sb.ToString();
   }

   private static string? ExtractHeaderLanguage(ReadOnlySpan<char> headerText)
   {
      var remaining = headerText;

      while (!remaining.IsEmpty)
      {
         var nl = remaining.IndexOf('\n');
         ReadOnlySpan<char> line;

         if (nl >= 0)
         {
            line = remaining[..nl];
            remaining = remaining[(nl + 1)..];
         }
         else
         {
            line = remaining;
            remaining = [];
         }

         if (line.StartsWith("Language:", StringComparison.OrdinalIgnoreCase))
         {
            var lang = line[9..].Trim();

            if (!lang.IsEmpty)
            {
               return lang.ToString();
            }
         }
      }

      return null;
   }

   private static string UnescapePoString(ReadOnlySpan<char> literal)
   {
      if (literal.Length < 2 || literal[0] != '"' || literal[^1] != '"')
      {
         throw new FormatException($"Malformed PO string literal: '{literal.ToString()}'.");
      }

      var inner = literal[1..^1];

      if (inner.IndexOf('\\') < 0)
      {
         return inner.ToString();
      }

      var sb = new StringBuilder(inner.Length);

      for (var i = 0; i < inner.Length; i++)
      {
         var ch = inner[i];

         if (ch == '\\' && i + 1 < inner.Length)
         {
            i++;
            var next = inner[i];

            sb.Append(next switch
            {
               'n' => '\n',
               'r' => '\r',
               't' => '\t',
               '"' => '"',
               '\\' => '\\',
               _ => next
            });
         }
         else
         {
            sb.Append(ch);
         }
      }

      return sb.ToString();
   }

   private static bool IsPoDirective(ReadOnlySpan<char> line, ReadOnlySpan<char> keyword)
      => line.StartsWith(keyword, StringComparison.Ordinal)
         && line.Length > keyword.Length
         && (char.IsWhiteSpace(line[keyword.Length]) || line[keyword.Length] == '"');

   private enum ActiveField : byte
   {
      None = 0,
      MsgCtxt = 1,
      MsgId = 2,
      MsgIdPlural = 3,
      MsgStr = 4,
      MsgStrPlural = 5
   }
}
