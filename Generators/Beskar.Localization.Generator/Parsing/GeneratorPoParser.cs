using System.Globalization;
using System.Text;
using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;
using Beskar.Localization.Generator.Models;

namespace Beskar.Localization.Generator.Parsing;

internal static class GeneratorPoParser
{
   public static (SequenceArray<ParsedCatalogEntrySpec> Entries, string? HeaderLanguage, SequenceArray<DiagnosticSpec> Diagnostics) Parse(
      string filePath,
      string text,
      string fallbackLocaleNormalized,
      CancellationToken cancellationToken)
   {
      var entries = new List<ParsedCatalogEntrySpec>();
      var seenKeys = new HashSet<string>(StringComparer.Ordinal);
      var diagnostics = new List<DiagnosticSpec>();
      string? headerLanguage = null;

      string? msgCtxt = null;
      string? msgId = null;
      string? msgIdPlural = null;
      string? msgStr = null;
      Dictionary<int, string>? msgStrPlurals = null;
      StringBuilder? commentBuilder = null;
      var isFuzzy = false;
      var entryLine = 0;
      var entryStartOffset = 0;
      var activeField = ActiveField.None;
      var activePluralIndex = -1;

      var fileName = Path.GetFileName(filePath);
      var pos = 0;
      var lineNum = 0;

      if (text.Length > 0 && text[0] == '\uFEFF')
      {
         pos = 1;
      }

      while (pos <= text.Length)
      {
         cancellationToken.ThrowIfCancellationRequested();

         if (pos == text.Length)
         {
            break;
         }

         var lineStart = pos;
         var nl = text.IndexOf('\n', pos);
         string rawLine;

         if (nl >= 0)
         {
            rawLine = text.Substring(pos, nl - pos);
            pos = nl + 1;
         }
         else
         {
            rawLine = text.Substring(pos);
            pos = text.Length;
         }

         if (rawLine.Length > 0 && rawLine[rawLine.Length - 1] == '\r')
         {
            rawLine = rawLine.Substring(0, rawLine.Length - 1);
         }

         var line = rawLine.Trim();

         if (line.Length == 0)
         {
            Flush();
            lineNum++;
            continue;
         }

         if (line[0] == '#')
         {
            if (line.Length >= 2 && line[1] == ',')
            {
               if (line.IndexOf("fuzzy", 2, StringComparison.OrdinalIgnoreCase) >= 0)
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

               commentBuilder.Append(line.Substring(2).Trim());
            }

            lineNum++;
            continue;
         }

         if (line[0] == '"')
         {
            if (!TryUnescapePoString(line, out var chunk, out var error))
            {
               diagnostics.Add(new DiagnosticSpec(
                  "BLOC005",
                  [fileName, error],
                  LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
               lineNum++;
               continue;
            }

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

            lineNum++;
            continue;
         }

         if (line.StartsWith("msgctxt", StringComparison.Ordinal))
         {
            if (msgId is not null && (msgStr is not null || msgStrPlurals is not null))
            {
               Flush();
            }

            if (msgCtxt is null && msgId is null)
            {
               entryLine = lineNum;
               entryStartOffset = lineStart;
            }

            activeField = ActiveField.MsgCtxt;

            if (!TryUnescapePoString(line.Substring(7).Trim(), out msgCtxt, out var err))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, err], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
            }

            lineNum++;
            continue;
         }

         if (line.StartsWith("msgid_plural", StringComparison.Ordinal))
         {
            activeField = ActiveField.MsgIdPlural;

            if (!TryUnescapePoString(line.Substring(12).Trim(), out msgIdPlural, out var err))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, err], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
            }

            lineNum++;
            continue;
         }

         if (line.StartsWith("msgid", StringComparison.Ordinal))
         {
            if (msgId is not null && (msgStr is not null || msgStrPlurals is not null))
            {
               Flush();
            }

            if (msgCtxt is null)
            {
               entryLine = lineNum;
               entryStartOffset = lineStart;
            }

            activeField = ActiveField.MsgId;

            if (!TryUnescapePoString(line.Substring(5).Trim(), out msgId, out var err))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, err], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
            }

            lineNum++;
            continue;
         }

         if (line.StartsWith("msgstr[", StringComparison.Ordinal))
         {
            var closeBracket = line.IndexOf(']');

            if (closeBracket <= 7
               || !int.TryParse(line.Substring(7, closeBracket - 7), NumberStyles.None, CultureInfo.InvariantCulture, out var slot))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, "Invalid msgstr[N] plural index."], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
               lineNum++;
               continue;
            }

            if (!TryUnescapePoString(line.Substring(closeBracket + 1).Trim(), out var pluralVal, out var err))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, err], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
               lineNum++;
               continue;
            }

            msgStrPlurals ??= new Dictionary<int, string>();
            activeField = ActiveField.MsgStrPlural;
            activePluralIndex = slot;
            msgStrPlurals[slot] = pluralVal;
            lineNum++;
            continue;
         }

         if (line.StartsWith("msgstr", StringComparison.Ordinal))
         {
            activeField = ActiveField.MsgStr;

            if (!TryUnescapePoString(line.Substring(6).Trim(), out msgStr, out var err))
            {
               diagnostics.Add(new DiagnosticSpec("BLOC005", [fileName, err], LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
            }

            lineNum++;
            continue;
         }

         diagnostics.Add(new DiagnosticSpec(
            "BLOC005",
            [fileName, $"Unexpected PO directive on line {lineNum + 1}: '{line}'."],
            LocationSpec.FromAdditionalFile(filePath, lineNum, 0, lineStart, Math.Max(1, rawLine.Length))));
         lineNum++;
      }

      Flush();

      return (
         new SequenceArray<ParsedCatalogEntrySpec>(entries.ToArray()),
         headerLanguage,
         new SequenceArray<DiagnosticSpec>(diagnostics.ToArray()));

      void Flush()
      {
         if (msgId is not null)
         {
            if (msgId.Length == 0 && msgCtxt is null)
            {
               if (!string.IsNullOrEmpty(msgStr))
               {
                  headerLanguage = ExtractHeaderLanguage(msgStr!);
               }
            }
            else
            {
               var key = string.IsNullOrEmpty(msgCtxt) ? msgId : msgCtxt + "." + msgId;
               var loc = LocationSpec.FromAdditionalFile(filePath, entryLine, 0, entryStartOffset, Math.Max(1, key.Length));

               if (!seenKeys.Add(key))
               {
                  diagnostics.Add(new DiagnosticSpec("BLOC006", [key, fileName], loc));
               }
               else
               {
                  var desc = commentBuilder is { Length: > 0 } ? commentBuilder.ToString() : null;
                  var effectiveLocale = !string.IsNullOrEmpty(fallbackLocaleNormalized)
                     ? fallbackLocaleNormalized
                     : (!string.IsNullOrEmpty(headerLanguage) ? headerLanguage!.ToLowerInvariant().Replace('_', '-') : "en");

                  string template;

                  if (msgStrPlurals is { Count: > 0 })
                  {
                     var sb = new StringBuilder();
                     sb.Append("{count, plural,");
                     var hasOther = false;
                     string? fallbackValue = null;

                     foreach (var pair in msgStrPlurals.OrderBy(static p => p.Key))
                     {
                        var cat = GeneratorLocaleHelper.MapGettextPluralIndexToCategory(effectiveLocale, pair.Key, msgStrPlurals.Count);

                        if (cat == "other")
                        {
                           hasOther = true;
                        }

                        fallbackValue ??= pair.Value;
                        sb.Append(' ').Append(cat).Append('{').Append(pair.Value).Append('}');
                     }

                     if (!hasOther)
                     {
                        sb.Append(" other{").Append(fallbackValue ?? string.Empty).Append('}');
                     }

                     sb.Append('}');
                     template = sb.ToString();
                  }
                  else
                  {
                     template = msgStr ?? string.Empty;
                  }

                  entries.Add(new ParsedCatalogEntrySpec(key, template, desc, isFuzzy, [], loc));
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
   }

   private static string? ExtractHeaderLanguage(string headerText)
   {
      var lines = headerText.Split('\n');

      for (var i = 0; i < lines.Length; i++)
      {
         var line = lines[i].Trim();

         if (line.StartsWith("Language:", StringComparison.OrdinalIgnoreCase))
         {
            var lang = line.Substring(9).Trim();

            if (lang.Length > 0)
            {
               return lang;
            }
         }
      }

      return null;
   }

   private static bool TryUnescapePoString(string literal, out string value, out string error)
   {
      value = string.Empty;
      error = string.Empty;

      if (literal.Length < 2 || literal[0] != '"' || literal[literal.Length - 1] != '"')
      {
         error = $"Malformed PO string literal: '{literal}'.";
         return false;
      }

      var inner = literal.Substring(1, literal.Length - 2);

      if (inner.IndexOf('\\') < 0)
      {
         value = inner;
         return true;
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

      value = sb.ToString();
      return true;
   }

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
