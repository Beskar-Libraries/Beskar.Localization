using System.Buffers;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Memory.Owners;

namespace Beskar.Localization.Formatting;

/// <summary>
/// Zero-allocation <see cref="IBufferWriter{T}"/> formatting and escaping primitives for both UTF-16 (<c>char</c>) and UTF-8 (<c>byte</c>) outputs.
/// </summary>
public static class LocalizationBufferWriter
{
   private const int StackScratchChars = 128;
   private const int StackScratchBytes = 256;

   /// <summary>Writes a literal character span directly into <paramref name="writer"/>.</summary>
   [MethodImpl(MethodImplOptions.AggressiveInlining)]
   public static void WriteLiteral(IBufferWriter<char> writer, ReadOnlySpan<char> literal)
   {
      if (literal.IsEmpty)
      {
         return;
      }

      var dest = writer.GetSpan(literal.Length);
      literal.CopyTo(dest);
      writer.Advance(literal.Length);
   }

   /// <summary>Writes a literal UTF-8 byte span directly into <paramref name="writer"/>.</summary>
   [MethodImpl(MethodImplOptions.AggressiveInlining)]
   public static void WriteLiteralUtf8(IBufferWriter<byte> writer, ReadOnlySpan<byte> literalUtf8)
   {
      if (literalUtf8.IsEmpty)
      {
         return;
      }

      var dest = writer.GetSpan(literalUtf8.Length);
      literalUtf8.CopyTo(dest);
      writer.Advance(literalUtf8.Length);
   }

   /// <summary>Writes a character span into <paramref name="writer"/> applying optional output escaping.</summary>
   public static void WriteText(IBufferWriter<char> writer, ReadOnlySpan<char> value, TextEscapeMode escapeMode = TextEscapeMode.None)
   {
      if (value.IsEmpty)
      {
         return;
      }

      switch (escapeMode)
      {
         case TextEscapeMode.None:
            WriteLiteral(writer, value);
            break;

         case TextEscapeMode.Html:
         case TextEscapeMode.HtmlAttribute:
            WriteHtmlEscaped(writer, value, escapeMode == TextEscapeMode.HtmlAttribute);
            break;

         case TextEscapeMode.JsonString:
            WriteJsonEscaped(writer, value);
            break;

         case TextEscapeMode.UrlComponent:
            WriteUrlEscaped(writer, value);
            break;

         default:
            WriteLiteral(writer, value);
            break;
      }
   }

   /// <summary>Writes a character span encoded as UTF-8 into <paramref name="writer"/> with optional output escaping.</summary>
   public static void WriteTextUtf8(IBufferWriter<byte> writer, ReadOnlySpan<char> value, TextEscapeMode escapeMode = TextEscapeMode.None)
   {
      if (value.IsEmpty)
      {
         return;
      }

      if (escapeMode == TextEscapeMode.None)
      {
         var maxBytes = Encoding.UTF8.GetMaxByteCount(value.Length);
         var dest = writer.GetSpan(maxBytes);
         var written = Encoding.UTF8.GetBytes(value, dest);
         writer.Advance(written);
         return;
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         WriteText(temp, value, escapeMode);
         WriteTextUtf8(writer, temp.WrittenSpan, TextEscapeMode.None);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   /// <summary>Writes a UTF-8 byte span into <paramref name="writer"/> with optional output escaping.</summary>
   public static void WriteUtf8Bytes(IBufferWriter<byte> writer, ReadOnlySpan<byte> utf8Value, TextEscapeMode escapeMode = TextEscapeMode.None)
   {
      if (utf8Value.IsEmpty)
      {
         return;
      }

      switch (escapeMode)
      {
         case TextEscapeMode.None:
            WriteLiteralUtf8(writer, utf8Value);
            break;

         case TextEscapeMode.Html:
         case TextEscapeMode.HtmlAttribute:
            WriteHtmlEscapedUtf8(writer, utf8Value, escapeMode == TextEscapeMode.HtmlAttribute);
            break;

         case TextEscapeMode.JsonString:
            WriteJsonEscapedUtf8(writer, utf8Value);
            break;

         case TextEscapeMode.UrlComponent:
            WriteUrlEscapedUtf8(writer, utf8Value);
            break;

         default:
            WriteLiteralUtf8(writer, utf8Value);
            break;
      }
   }

   /// <summary>Writes any <see cref="ISpanFormattable"/> value into <paramref name="writer"/> using explicit <paramref name="provider"/> with zero intermediate heap allocations.</summary>
   public static void WriteFormattable<T>(
      IBufferWriter<char> writer,
      T value,
      ReadOnlySpan<char> format,
      IFormatProvider provider,
      TextEscapeMode escapeMode = TextEscapeMode.None)
      where T : ISpanFormattable
   {
      if (escapeMode == TextEscapeMode.None)
      {
         var dest = writer.GetSpan(StackScratchChars);

         if (value.TryFormat(dest, out var written, format, provider))
         {
            writer.Advance(written);
            return;
         }

         var size = Math.Max(dest.Length * 2, 256);

         while (true)
         {
            dest = writer.GetSpan(size);

            if (value.TryFormat(dest, out written, format, provider))
            {
               writer.Advance(written);
               return;
            }

            if (size >= 65_536)
            {
               WriteLiteral(writer, value.ToString(format.IsEmpty ? null : format.ToString(), provider).AsSpan());
               return;
            }

            size *= 2;
         }
      }

      Span<char> scratch = stackalloc char[StackScratchChars];

      if (value.TryFormat(scratch, out var scratchWritten, format, provider))
      {
         WriteText(writer, scratch[..scratchWritten], escapeMode);
         return;
      }

      var formatted = value.ToString(format.IsEmpty ? null : format.ToString(), provider);
      WriteText(writer, formatted.AsSpan(), escapeMode);
   }

   /// <summary>Writes any <see cref="IUtf8SpanFormattable"/> value directly as UTF-8 bytes into <paramref name="writer"/> using explicit <paramref name="provider"/>.</summary>
   public static void WriteFormattableUtf8<T>(
      IBufferWriter<byte> writer,
      T value,
      ReadOnlySpan<char> format,
      IFormatProvider provider,
      TextEscapeMode escapeMode = TextEscapeMode.None)
      where T : IUtf8SpanFormattable
   {
      if (escapeMode == TextEscapeMode.None)
      {
         var dest = writer.GetSpan(StackScratchBytes);

         if (value.TryFormat(dest, out var written, format, provider))
         {
            writer.Advance(written);
            return;
         }

         var size = Math.Max(dest.Length * 2, 512);

         while (true)
         {
            dest = writer.GetSpan(size);

            if (value.TryFormat(dest, out written, format, provider))
            {
               writer.Advance(written);
               return;
            }

            if (size >= 65_536)
            {
               break;
            }

            size *= 2;
         }
      }

      Span<byte> scratch = stackalloc byte[StackScratchBytes];

      if (value.TryFormat(scratch, out var scratchWritten, format, provider))
      {
         WriteUtf8Bytes(writer, scratch[..scratchWritten], escapeMode);
         return;
      }

      var temp = CharBufferWriterPool.Rent();

      try
      {
         if (value is ISpanFormattable spanFormattable)
         {
            WriteFormattable(temp, spanFormattable, format, provider, escapeMode);
         }
         else
         {
            WriteText(temp, value.ToString().AsSpan(), escapeMode);
         }

         WriteTextUtf8(writer, temp.WrittenSpan, TextEscapeMode.None);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   /// <summary>Writes a <see cref="bool"/> value directly into <paramref name="writer"/>.</summary>
   public static void WriteBoolean(IBufferWriter<char> writer, bool value, TextEscapeMode escapeMode = TextEscapeMode.None)
      => WriteText(writer, value ? "true" : "false", escapeMode);

   /// <summary>Writes a <see cref="bool"/> value directly as UTF-8 bytes into <paramref name="writer"/>.</summary>
   public static void WriteBooleanUtf8(IBufferWriter<byte> writer, bool value, TextEscapeMode escapeMode = TextEscapeMode.None)
      => WriteUtf8Bytes(writer, value ? "true"u8 : "false"u8, escapeMode);

   /// <summary>Writes a strongly-typed <see cref="LocalizationArgument"/> into <paramref name="writer"/> without boxing.</summary>
   public static void WriteArgument(
      IBufferWriter<char> writer,
      in LocalizationArgument argument,
      ReadOnlySpan<char> format,
      IFormatProvider provider,
      TextEscapeMode escapeMode = TextEscapeMode.None)
   {
      switch (argument.Kind)
      {
         case PlaceholderTypeKind.String:
            WriteText(writer, argument.StringValue.AsSpan(), escapeMode);
            break;

         case PlaceholderTypeKind.Int32:
            WriteFormattable(writer, (int)argument.Int64Value, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Int64:
            WriteFormattable(writer, argument.Int64Value, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Double:
            WriteFormattable(writer, argument.DoubleValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Decimal:
            WriteFormattable(writer, argument.DecimalValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateTime:
            WriteFormattable(writer, argument.DateTimeOffsetValue.DateTime, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateTimeOffset:
            WriteFormattable(writer, argument.DateTimeOffsetValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateOnly:
            WriteFormattable(writer, argument.DateOnlyValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.TimeOnly:
            WriteFormattable(writer, argument.TimeOnlyValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Guid:
            WriteFormattable(writer, argument.GuidValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Boolean:
            WriteBoolean(writer, argument.BooleanValue, escapeMode);
            break;

         default:
            WriteText(writer, argument.StringValue.AsSpan(), escapeMode);
            break;
      }
   }

   /// <summary>Writes a strongly-typed <see cref="LocalizationArgument"/> directly as UTF-8 bytes into <paramref name="writer"/> without boxing.</summary>
   public static void WriteArgumentUtf8(
      IBufferWriter<byte> writer,
      in LocalizationArgument argument,
      ReadOnlySpan<char> format,
      IFormatProvider provider,
      TextEscapeMode escapeMode = TextEscapeMode.None)
   {
      switch (argument.Kind)
      {
         case PlaceholderTypeKind.String:
            WriteTextUtf8(writer, argument.StringValue.AsSpan(), escapeMode);
            break;

         case PlaceholderTypeKind.Int32:
            WriteFormattableUtf8(writer, (int)argument.Int64Value, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Int64:
            WriteFormattableUtf8(writer, argument.Int64Value, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Double:
            WriteFormattableUtf8(writer, argument.DoubleValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Decimal:
            WriteFormattableUtf8(writer, argument.DecimalValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateTime:
            WriteFormattableUtf8(writer, argument.DateTimeOffsetValue.DateTime, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateTimeOffset:
            WriteFormattableUtf8(writer, argument.DateTimeOffsetValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.DateOnly:
            WriteFormattableUtf8(writer, argument.DateOnlyValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.TimeOnly:
            WriteFormattableUtf8(writer, argument.TimeOnlyValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Guid:
            WriteFormattableUtf8(writer, argument.GuidValue, format, provider, escapeMode);
            break;

         case PlaceholderTypeKind.Boolean:
            WriteBooleanUtf8(writer, argument.BooleanValue, escapeMode);
            break;

         default:
            WriteTextUtf8(writer, argument.StringValue.AsSpan(), escapeMode);
            break;
      }
   }

   /// <summary>Maps an ICU number/date/time style token to a standard .NET format specifier.</summary>
   public static ReadOnlySpan<char> MapIcuFormatSpecifier(ReadOnlySpan<char> icuType, ReadOnlySpan<char> icuStyle)
   {
      var style = icuStyle.Trim();

      if (icuType.Equals("number", StringComparison.OrdinalIgnoreCase))
      {
         if (style.IsEmpty)
         {
            return "N";
         }

         if (style.Equals("currency", StringComparison.OrdinalIgnoreCase))
         {
            return "C";
         }

         if (style.Equals("percent", StringComparison.OrdinalIgnoreCase))
         {
            return "P0";
         }

         if (style.Equals("integer", StringComparison.OrdinalIgnoreCase))
         {
            return "N0";
         }

         if (style.StartsWith("::", StringComparison.Ordinal))
         {
            return style[2..].Trim();
         }

         return style;
      }

      if (icuType.Equals("date", StringComparison.OrdinalIgnoreCase))
      {
         if (style.IsEmpty || style.Equals("short", StringComparison.OrdinalIgnoreCase) || style.Equals("medium", StringComparison.OrdinalIgnoreCase))
         {
            return "d";
         }

         if (style.Equals("long", StringComparison.OrdinalIgnoreCase) || style.Equals("full", StringComparison.OrdinalIgnoreCase))
         {
            return "D";
         }

         return style;
      }

      if (icuType.Equals("time", StringComparison.OrdinalIgnoreCase))
      {
         if (style.IsEmpty || style.Equals("short", StringComparison.OrdinalIgnoreCase))
         {
            return "t";
         }

         if (style.Equals("medium", StringComparison.OrdinalIgnoreCase)
            || style.Equals("long", StringComparison.OrdinalIgnoreCase)
            || style.Equals("full", StringComparison.OrdinalIgnoreCase))
         {
            return "T";
         }

         return style;
      }

      return style;
   }

   private static void WriteHtmlEscaped(IBufferWriter<char> writer, ReadOnlySpan<char> value, bool attribute)
   {
      var segmentStart = 0;

      for (var i = 0; i < value.Length; i++)
      {
         var ch = value[i];
         scoped ReadOnlySpan<char> replacement = ch switch
         {
            '&' => "&amp;",
            '<' => "&lt;",
            '>' => "&gt;",
            '"' => "&quot;",
            '\'' => "&#39;",
            '\r' when attribute => "&#13;",
            '\n' when attribute => "&#10;",
            _ => []
         };

         if (replacement.IsEmpty)
         {
            continue;
         }

         if (i > segmentStart)
         {
            WriteLiteral(writer, value[segmentStart..i]);
         }

         WriteLiteral(writer, replacement);
         segmentStart = i + 1;
      }

      if (segmentStart < value.Length)
      {
         WriteLiteral(writer, value[segmentStart..]);
      }
   }

   private static void WriteHtmlEscapedUtf8(IBufferWriter<byte> writer, ReadOnlySpan<byte> value, bool attribute)
   {
      var segmentStart = 0;

      for (var i = 0; i < value.Length; i++)
      {
         var b = value[i];
         scoped ReadOnlySpan<byte> replacement = b switch
         {
            (byte)'&' => "&amp;"u8,
            (byte)'<' => "&lt;"u8,
            (byte)'>' => "&gt;"u8,
            (byte)'"' => "&quot;"u8,
            (byte)'\'' => "&#39;"u8,
            (byte)'\r' when attribute => "&#13;"u8,
            (byte)'\n' when attribute => "&#10;"u8,
            _ => []
         };

         if (replacement.IsEmpty)
         {
            continue;
         }

         if (i > segmentStart)
         {
            WriteLiteralUtf8(writer, value[segmentStart..i]);
         }

         WriteLiteralUtf8(writer, replacement);
         segmentStart = i + 1;
      }

      if (segmentStart < value.Length)
      {
         WriteLiteralUtf8(writer, value[segmentStart..]);
      }
   }

   private static void WriteJsonEscaped(IBufferWriter<char> writer, ReadOnlySpan<char> value)
   {
      var segmentStart = 0;
      Span<char> unicodeEscape = stackalloc char[6];
      unicodeEscape[0] = '\\';
      unicodeEscape[1] = 'u';

      for (var i = 0; i < value.Length; i++)
      {
         var ch = value[i];
         scoped ReadOnlySpan<char> replacement = ch switch
         {
            '"' => "\\\"",
            '\\' => "\\\\",
            '\b' => "\\b",
            '\f' => "\\f",
            '\n' => "\\n",
            '\r' => "\\r",
            '\t' => "\\t",
            _ => []
         };

         if (replacement.IsEmpty && ch < 0x20)
         {
            ((int)ch).TryFormat(unicodeEscape[2..], out _, "X4", CultureInfo.InvariantCulture);
            replacement = unicodeEscape;
         }

         if (replacement.IsEmpty)
         {
            continue;
         }

         if (i > segmentStart)
         {
            WriteLiteral(writer, value[segmentStart..i]);
         }

         WriteLiteral(writer, replacement);
         segmentStart = i + 1;
      }

      if (segmentStart < value.Length)
      {
         WriteLiteral(writer, value[segmentStart..]);
      }
   }

   private static void WriteJsonEscapedUtf8(IBufferWriter<byte> writer, ReadOnlySpan<byte> value)
   {
      var segmentStart = 0;
      Span<byte> unicodeEscape = stackalloc byte[6];
      unicodeEscape[0] = (byte)'\\';
      unicodeEscape[1] = (byte)'u';

      for (var i = 0; i < value.Length; i++)
      {
         var b = value[i];
         scoped ReadOnlySpan<byte> replacement = b switch
         {
            (byte)'"' => "\\\""u8,
            (byte)'\\' => "\\\\"u8,
            (byte)'\b' => "\\b"u8,
            (byte)'\f' => "\\f"u8,
            (byte)'\n' => "\\n"u8,
            (byte)'\r' => "\\r"u8,
            (byte)'\t' => "\\t"u8,
            _ => []
         };

         if (replacement.IsEmpty && b < 0x20)
         {
            ((int)b).TryFormat(unicodeEscape[2..], out _, "X4", CultureInfo.InvariantCulture);
            replacement = unicodeEscape;
         }

         if (replacement.IsEmpty)
         {
            continue;
         }

         if (i > segmentStart)
         {
            WriteLiteralUtf8(writer, value[segmentStart..i]);
         }

         WriteLiteralUtf8(writer, replacement);
         segmentStart = i + 1;
      }

      if (segmentStart < value.Length)
      {
         WriteLiteralUtf8(writer, value[segmentStart..]);
      }
   }

   private static void WriteUrlEscaped(IBufferWriter<char> writer, ReadOnlySpan<char> value)
   {
      var maxBytes = Encoding.UTF8.GetMaxByteCount(value.Length);
      Span<byte> stackBuf = stackalloc byte[StackScratchBytes];
      using var owner = maxBytes <= stackBuf.Length
         ? new SpanOwner<byte>(stackBuf[..maxBytes])
         : new SpanOwner<byte>(maxBytes, clearArray: false);

      var byteCount = Encoding.UTF8.GetBytes(value, owner.Span);
      Span<char> hex = stackalloc char[3];
      hex[0] = '%';
      var segmentStart = 0;

      for (var i = 0; i < byteCount; i++)
      {
         var b = owner.Span[i];

         if (IsUnreservedUriByte(b))
         {
            continue;
         }

         if (i > segmentStart)
         {
            var runLen = i - segmentStart;
            var dest = writer.GetSpan(runLen);

            for (var k = 0; k < runLen; k++)
            {
               dest[k] = (char)owner.Span[segmentStart + k];
            }

            writer.Advance(runLen);
         }

         hex[1] = GetHexUpper(b >> 4);
         hex[2] = GetHexUpper(b & 0xF);
         WriteLiteral(writer, hex);
         segmentStart = i + 1;
      }

      if (segmentStart < byteCount)
      {
         var runLen = byteCount - segmentStart;
         var dest = writer.GetSpan(runLen);

         for (var k = 0; k < runLen; k++)
         {
            dest[k] = (char)owner.Span[segmentStart + k];
         }

         writer.Advance(runLen);
      }
   }

   private static void WriteUrlEscapedUtf8(IBufferWriter<byte> writer, ReadOnlySpan<byte> value)
   {
      Span<byte> hex = stackalloc byte[3];
      hex[0] = (byte)'%';
      var segmentStart = 0;

      for (var i = 0; i < value.Length; i++)
      {
         var b = value[i];

         if (IsUnreservedUriByte(b))
         {
            continue;
         }

         if (i > segmentStart)
         {
            WriteLiteralUtf8(writer, value[segmentStart..i]);
         }

         hex[1] = (byte)GetHexUpper(b >> 4);
         hex[2] = (byte)GetHexUpper(b & 0xF);
         WriteLiteralUtf8(writer, hex);
         segmentStart = i + 1;
      }

      if (segmentStart < value.Length)
      {
         WriteLiteralUtf8(writer, value[segmentStart..]);
      }
   }

   private static bool IsUnreservedUriByte(byte b)
      => (b is >= (byte)'a' and <= (byte)'z')
         || (b is >= (byte)'A' and <= (byte)'Z')
         || (b is >= (byte)'0' and <= (byte)'9')
         || b is (byte)'-' or (byte)'.' or (byte)'_' or (byte)'~';

   private static char GetHexUpper(int nibble)
      => (char)(nibble < 10 ? '0' + nibble : 'A' + (nibble - 10));
}
