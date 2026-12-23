using System.Globalization;
using System.Text;
using Beskar.Localization.Generator.Helpers.Diagnostics;
using Beskar.Localization.Generator.Helpers.Memory;
using Beskar.Localization.Generator.Models;

namespace Beskar.Localization.Generator.Parsing;

internal sealed class GeneratorJsonParser
{
   private const int MaxDepth = 32;

   private readonly string _filePath;
   private readonly string _text;
   private readonly List<ParsedCatalogEntrySpec> _entries = [];
   private readonly HashSet<string> _seenKeys = new(StringComparer.Ordinal);
   private readonly List<DiagnosticSpec> _diagnostics = [];
   private readonly StringBuilder _stringBuilder = new(64);

   private int _pos;
   private int _line;
   private int _col;

   private GeneratorJsonParser(string filePath, string text)
   {
      _filePath = filePath;
      _text = text;
   }

   public static (SequenceArray<ParsedCatalogEntrySpec> Entries, SequenceArray<DiagnosticSpec> Diagnostics) Parse(
      string filePath,
      string text,
      CancellationToken cancellationToken)
   {
      var parser = new GeneratorJsonParser(filePath, text);
      parser.ParseRoot(cancellationToken);

      return (
         new SequenceArray<ParsedCatalogEntrySpec>(parser._entries.ToArray()),
         new SequenceArray<DiagnosticSpec>(parser._diagnostics.ToArray()));
   }

   private void ParseRoot(CancellationToken ct)
   {
      SkipBom();
      SkipWhitespace();

      if (_pos >= _text.Length)
      {
         AddSyntaxError("JSON localization catalog file is empty.");
         return;
      }

      if (_text[_pos] != '{')
      {
         AddSyntaxError("JSON localization catalog root must be an object '{...}'.");
         return;
      }

      if (!ParseObject(string.Empty, 0, ct))
      {
         return;
      }

      SkipWhitespace();

      if (_pos < _text.Length)
      {
         AddSyntaxError("Unexpected trailing content after root JSON object.");
      }
   }

   private bool ParseObject(string prefix, int depth, CancellationToken ct)
   {
      ct.ThrowIfCancellationRequested();

      if (depth > MaxDepth)
      {
         AddSyntaxError($"JSON object nesting exceeds maximum depth ({MaxDepth}).");
         return false;
      }

      if (!ConsumeChar('{'))
      {
         AddSyntaxError("Expected '{'.");
         return false;
      }

      SkipWhitespace();

      if (PeekChar() == '}')
      {
         Advance();
         return true;
      }

      while (true)
      {
         ct.ThrowIfCancellationRequested();
         SkipWhitespace();

         var keyLine = _line;
         var keyCol = _col;
         var keyStart = _pos;

         if (!TryReadString(out var propName))
         {
            AddSyntaxError("Expected quoted JSON property name.");
            return false;
         }

         var keyLoc = LocationSpec.FromAdditionalFile(_filePath, keyLine, keyCol, keyStart, Math.Max(1, _pos - keyStart));
         var fullKey = string.IsNullOrEmpty(prefix) ? propName : prefix + "." + propName;

         SkipWhitespace();

         if (!ConsumeChar(':'))
         {
            AddSyntaxError($"Expected ':' after property '{propName}'.");
            return false;
         }

         SkipWhitespace();

         if (_pos >= _text.Length)
         {
            AddSyntaxError($"Unexpected end of JSON after property '{fullKey}'.");
            return false;
         }

         var ch = _text[_pos];

         if (ch == '"')
         {
            if (!TryReadString(out var value))
            {
               return false;
            }

            AddEntry(fullKey, value, null, false, [], keyLoc);
         }
         else if (ch == '{')
         {
            var savedPos = _pos;
            var savedLine = _line;
            var savedCol = _col;

            if (TryPeekIsStructuredEntry(out var isStructured) && isStructured)
            {
               _pos = savedPos;
               _line = savedLine;
               _col = savedCol;

               if (!ParseStructuredEntry(fullKey, keyLoc, ct))
               {
                  return false;
               }
            }
            else
            {
               _pos = savedPos;
               _line = savedLine;
               _col = savedCol;

               if (!ParseObject(fullKey, depth + 1, ct))
               {
                  return false;
               }
            }
         }
         else
         {
            AddSyntaxError($"Expected string or object value for localization key '{fullKey}'.");
            return false;
         }

         SkipWhitespace();

         if (PeekChar() == ',')
         {
            Advance();
            SkipWhitespace();

            if (PeekChar() == '}')
            {
               Advance();
               return true;
            }

            continue;
         }

         if (PeekChar() == '}')
         {
            Advance();
            return true;
         }

         AddSyntaxError($"Expected ',' or '}}' after property '{fullKey}'.");
         return false;
      }
   }

   private bool TryPeekIsStructuredEntry(out bool isStructured)
   {
      isStructured = false;

      if (!ConsumeChar('{'))
      {
         return false;
      }

      SkipWhitespace();

      if (PeekChar() == '}')
      {
         return true;
      }

      var hasValueOrPlural = false;

      while (_pos < _text.Length)
      {
         SkipWhitespace();

         if (!TryReadString(out var prop))
         {
            return false;
         }

         var isValue = prop == "value";
         var isPlural = prop == "plural";
         var isStringMeta = prop is "description" or "context";
         var isParams = prop == "params";

         if (!isValue && !isPlural && !isStringMeta && !isParams)
         {
            return true;
         }

         SkipWhitespace();

         if (!ConsumeChar(':'))
         {
            return false;
         }

         SkipWhitespace();

         if (isValue || isStringMeta)
         {
            if (PeekChar() != '"' || !TrySkipString())
            {
               return true;
            }

            if (isValue)
            {
               hasValueOrPlural = true;
            }
         }
         else
         {
            if (PeekChar() != '{' || !TrySkipFlatStringMap())
            {
               return true;
            }

            if (isPlural)
            {
               hasValueOrPlural = true;
            }
         }

         SkipWhitespace();

         if (PeekChar() == ',')
         {
            Advance();
            SkipWhitespace();

            if (PeekChar() == '}')
            {
               break;
            }

            continue;
         }

         if (PeekChar() == '}')
         {
            break;
         }

         return false;
      }

      isStructured = hasValueOrPlural;
      return true;
   }

   private bool TrySkipFlatStringMap()
   {
      if (!ConsumeChar('{'))
      {
         return false;
      }

      SkipWhitespace();

      while (_pos < _text.Length && PeekChar() != '}')
      {
         if (!TrySkipString())
         {
            return false;
         }

         SkipWhitespace();

         if (!ConsumeChar(':'))
         {
            return false;
         }

         SkipWhitespace();

         if (PeekChar() != '"' || !TrySkipString())
         {
            return false;
         }

         SkipWhitespace();

         if (PeekChar() == ',')
         {
            Advance();
            SkipWhitespace();
         }
      }

      return ConsumeChar('}');
   }

   private bool TrySkipString()
   {
      if (_pos >= _text.Length || _text[_pos] != '"')
      {
         return false;
      }

      Advance();

      while (_pos < _text.Length)
      {
         var ch = _text[_pos];

         if (ch == '"')
         {
            Advance();
            return true;
         }

         if (ch == '\\')
         {
            Advance();

            if (_pos >= _text.Length)
            {
               return false;
            }

            var esc = _text[_pos];
            Advance();

            if (esc == 'u')
            {
               if (_pos + 4 > _text.Length)
               {
                  return false;
               }

               _pos += 4;
               _col += 4;
            }

            continue;
         }

         if (ch < 0x20)
         {
            return false;
         }

         Advance();
      }

      return false;
   }

   private bool ParseStructuredEntry(string fullKey, LocationSpec keyLoc, CancellationToken ct)
   {
      ct.ThrowIfCancellationRequested();

      if (!ConsumeChar('{'))
      {
         return false;
      }

      string? value = null;
      string? description = null;
      Dictionary<string, string>? plurals = null;
      List<ParsedPlaceholderHintSpec>? paramHints = null;

      SkipWhitespace();

      while (_pos < _text.Length && PeekChar() != '}')
      {
         SkipWhitespace();

         if (!TryReadString(out var prop))
         {
            AddSyntaxError($"Expected property name inside structured entry '{fullKey}'.");
            return false;
         }

         SkipWhitespace();

         if (!ConsumeChar(':'))
         {
            AddSyntaxError($"Expected ':' after '{prop}' in structured entry '{fullKey}'.");
            return false;
         }

         SkipWhitespace();

         if (prop == "value")
         {
            if (!TryReadString(out var v))
            {
               AddSyntaxError($"Expected string for 'value' in '{fullKey}'.");
               return false;
            }

            value = v;
         }
         else if (prop == "description")
         {
            if (!TryReadString(out var d))
            {
               AddSyntaxError($"Expected string for 'description' in '{fullKey}'.");
               return false;
            }

            description = d;
         }
         else if (prop == "plural")
         {
            plurals = ReadStringMap($"plural of '{fullKey}'");

            if (plurals is null)
            {
               return false;
            }
         }
         else if (prop == "params")
         {
            var map = ReadStringMap($"params of '{fullKey}'");

            if (map is null)
            {
               return false;
            }

            paramHints = new List<ParsedPlaceholderHintSpec>(map.Count);

            foreach (var kv in map)
            {
               paramHints.Add(new ParsedPlaceholderHintSpec(kv.Key, kv.Value));
            }
         }
         else
         {
            if (!SkipJsonValue())
            {
               AddSyntaxError($"Invalid value for '{prop}' in '{fullKey}'.");
               return false;
            }
         }

         SkipWhitespace();

         if (PeekChar() == ',')
         {
            Advance();
            SkipWhitespace();
         }
      }

      if (!ConsumeChar('}'))
      {
         AddSyntaxError($"Expected '}}' closing structured entry '{fullKey}'.");
         return false;
      }

      if (value is null && plurals is not null)
      {
         var sb = new StringBuilder();
         sb.Append("{count, plural,");

         foreach (var kv in plurals)
         {
            sb.Append(' ').Append(kv.Key).Append('{').Append(kv.Value).Append('}');
         }

         sb.Append('}');
         value = sb.ToString();
      }

      AddEntry(
         fullKey,
         value ?? string.Empty,
         description,
         false,
         paramHints is null ? [] : new SequenceArray<ParsedPlaceholderHintSpec>(paramHints.ToArray()),
         keyLoc);

      return true;
   }

   private Dictionary<string, string>? ReadStringMap(string contextLabel)
   {
      if (!ConsumeChar('{'))
      {
         AddSyntaxError($"Expected '{{' for {contextLabel}.");
         return null;
      }

      var map = new Dictionary<string, string>(StringComparer.Ordinal);
      SkipWhitespace();

      while (_pos < _text.Length && PeekChar() != '}')
      {
         SkipWhitespace();

         if (!TryReadString(out var k))
         {
            AddSyntaxError($"Expected string key in {contextLabel}.");
            return null;
         }

         SkipWhitespace();

         if (!ConsumeChar(':'))
         {
            AddSyntaxError($"Expected ':' after '{k}' in {contextLabel}.");
            return null;
         }

         SkipWhitespace();

         if (!TryReadString(out var v))
         {
            AddSyntaxError($"Expected string value for '{k}' in {contextLabel}.");
            return null;
         }

         map[k] = v;
         SkipWhitespace();

         if (PeekChar() == ',')
         {
            Advance();
            SkipWhitespace();
         }
      }

      if (!ConsumeChar('}'))
      {
         AddSyntaxError($"Expected '}}' closing {contextLabel}.");
         return null;
      }

      return map;
   }

   private bool SkipJsonValue()
   {
      SkipWhitespace();

      if (_pos >= _text.Length)
      {
         return false;
      }

      var ch = _text[_pos];

      if (ch == '"')
      {
         return TrySkipString();
      }

      if (ch == '{')
      {
         Advance();
         SkipWhitespace();

         while (_pos < _text.Length && PeekChar() != '}')
         {
            if (!TrySkipString())
            {
               return false;
            }

            SkipWhitespace();

            if (!ConsumeChar(':'))
            {
               return false;
            }

            if (!SkipJsonValue())
            {
               return false;
            }

            SkipWhitespace();

            if (PeekChar() == ',')
            {
               Advance();
               SkipWhitespace();
            }
         }

         return ConsumeChar('}');
      }

      if (ch == '[')
      {
         Advance();
         SkipWhitespace();

         while (_pos < _text.Length && PeekChar() != ']')
         {
            if (!SkipJsonValue())
            {
               return false;
            }

            SkipWhitespace();

            if (PeekChar() == ',')
            {
               Advance();
               SkipWhitespace();
            }
         }

         return ConsumeChar(']');
      }

      while (_pos < _text.Length && _text[_pos] is not (',' or '}' or ']' or ' ' or '\t' or '\r' or '\n'))
      {
         Advance();
      }

      return true;
   }

   private void AddEntry(
      string fullKey,
      string template,
      string? description,
      bool isFuzzy,
      SequenceArray<ParsedPlaceholderHintSpec> hints,
      LocationSpec location)
   {
      if (!_seenKeys.Add(fullKey))
      {
         _diagnostics.Add(new DiagnosticSpec(
            "BLOC006",
            [fullKey, Path.GetFileName(_filePath)],
            location));
         return;
      }

      _entries.Add(new ParsedCatalogEntrySpec(fullKey, template, description, isFuzzy, hints, location));
   }

   private bool TryReadString(out string value)
   {
      value = string.Empty;

      if (!ConsumeChar('"'))
      {
         return false;
      }

      var fastStart = _pos;
      var scan = _pos;
      var len = _text.Length;

      while (scan < len)
      {
         var ch = _text[scan];

         if (ch == '"')
         {
            var count = scan - fastStart;
            value = count == 0 ? string.Empty : _text.Substring(fastStart, count);
            _col += count + 1;
            _pos = scan + 1;
            return true;
         }

         if (ch == '\\' || ch < 0x20)
         {
            break;
         }

         scan++;
      }

      var sb = _stringBuilder;
      sb.Clear();

      if (scan > fastStart)
      {
         sb.Append(_text, fastStart, scan - fastStart);
         _col += scan - fastStart;
         _pos = scan;
      }

      while (_pos < len)
      {
         var ch = _text[_pos];

         if (ch == '"')
         {
            Advance();
            value = sb.ToString();
            return true;
         }

         if (ch == '\\')
         {
            Advance();

            if (_pos >= len)
            {
               AddSyntaxError("Unterminated escape sequence in JSON string.");
               return false;
            }

            var esc = _text[_pos];
            Advance();

            switch (esc)
            {
               case '"':
                  sb.Append('"');
                  break;

               case '\\':
                  sb.Append('\\');
                  break;

               case '/':
                  sb.Append('/');
                  break;

               case 'b':
                  sb.Append('\b');
                  break;

               case 'f':
                  sb.Append('\f');
                  break;

               case 'n':
                  sb.Append('\n');
                  break;

               case 'r':
                  sb.Append('\r');
                  break;

               case 't':
                  sb.Append('\t');
                  break;

               case 'u':
                  if (_pos + 4 > len)
                  {
                     AddSyntaxError("Incomplete \\uXXXX escape sequence in JSON string.");
                     return false;
                  }

                  var hex = _text.Substring(_pos, 4);

                  if (!ushort.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var codeUnit))
                  {
                     AddSyntaxError($"Invalid unicode escape '\\u{hex}' in JSON string.");
                     return false;
                  }

                  _pos += 4;
                  _col += 4;
                  sb.Append((char)codeUnit);
                  break;

               default:
                  AddSyntaxError($"Invalid JSON escape character '\\{esc}'.");
                  return false;
            }

            continue;
         }

         if (ch < 0x20)
         {
            AddSyntaxError("Unescaped control character in JSON string.");
            return false;
         }

         sb.Append(ch);
         Advance();
      }

      AddSyntaxError("Unterminated JSON string literal.");
      return false;
   }

   private void SkipBom()
   {
      if (_pos < _text.Length && _text[_pos] == '\uFEFF')
      {
         _pos++;
      }
   }

   private void SkipWhitespace()
   {
      while (_pos < _text.Length)
      {
         var ch = _text[_pos];

         if (ch is ' ' or '\t' or '\r' or '\n')
         {
            Advance();
            continue;
         }

         if (ch == '/' && _pos + 1 < _text.Length)
         {
            var next = _text[_pos + 1];

            if (next == '/')
            {
               Advance();
               Advance();

               while (_pos < _text.Length && _text[_pos] != '\n')
               {
                  Advance();
               }

               continue;
            }

            if (next == '*')
            {
               Advance();
               Advance();

               while (_pos < _text.Length)
               {
                  if (_text[_pos] == '*' && _pos + 1 < _text.Length && _text[_pos + 1] == '/')
                  {
                     Advance();
                     Advance();
                     break;
                  }

                  Advance();
               }

               continue;
            }
         }

         break;
      }
   }

   private char PeekChar()
      => _pos < _text.Length ? _text[_pos] : '\0';

   private bool ConsumeChar(char expected)
   {
      if (_pos < _text.Length && _text[_pos] == expected)
      {
         Advance();
         return true;
      }

      return false;
   }

   private void Advance()
   {
      if (_pos >= _text.Length)
      {
         return;
      }

      if (_text[_pos] == '\n')
      {
         _line++;
         _col = 0;
      }
      else
      {
         _col++;
      }

      _pos++;
   }

   private void AddSyntaxError(string detail)
   {
      var loc = LocationSpec.FromAdditionalFile(_filePath, _line, _col, _pos, 1);
      _diagnostics.Add(new DiagnosticSpec(
         "BLOC005",
         [Path.GetFileName(_filePath), detail],
         loc));
   }
}
