using System.Buffers;
using System.Text;

namespace Beskar.Localization.Formatting;

/// <summary>
/// Enterprise pseudo-localization engine (<c>qps-ploc</c> accented/expanded and <c>qps-plocm</c> RTL mirrored)
/// that preserves <c>{placeholders}</c> and HTML tags intact for UI truncation, encoding, and layout testing.
/// </summary>
public static class PseudoLocalizer
{
   /// <summary>Canonical pseudo-locale tag for accented and expanded left-to-right text.</summary>
   public const string AccentedLocale = "qps-ploc";

   /// <summary>Canonical pseudo-locale tag for right-to-left mirrored text.</summary>
   public const string MirroredLocale = "qps-plocm";

   /// <summary>Returns whether <paramref name="locale"/> represents a built-in pseudo-localization tag.</summary>
   public static bool IsPseudoLocale(ReadOnlySpan<char> locale)
      => locale.Equals("qps-ploc", StringComparison.OrdinalIgnoreCase)
         || locale.Equals("qps-plocm", StringComparison.OrdinalIgnoreCase)
         || locale.Equals("en-XA", StringComparison.OrdinalIgnoreCase)
         || locale.Equals("ar-XB", StringComparison.OrdinalIgnoreCase);

   /// <summary>Returns whether <paramref name="locale"/> requests right-to-left pseudo-localization.</summary>
   public static bool IsMirroredPseudoLocale(ReadOnlySpan<char> locale)
      => locale.Equals("qps-plocm", StringComparison.OrdinalIgnoreCase)
         || locale.Equals("ar-XB", StringComparison.OrdinalIgnoreCase);

   /// <summary>Transforms <paramref name="source"/> into accented/expanded or RTL pseudo-localized text and writes it to <paramref name="writer"/>.</summary>
   public static void WritePseudoLocalized(
      IBufferWriter<char> writer,
      ReadOnlySpan<char> source,
      bool rightToLeft = false,
      bool preservePlaceholders = true)
   {
      ArgumentNullException.ThrowIfNull(writer);

      WriteChars(writer, rightToLeft ? "\u200F\u202E[" : "[!! ");

      var braceDepth = 0;
      var inHtmlTag = false;
      var visibleLetters = 0;

      for (var i = 0; i < source.Length; i++)
      {
         var ch = source[i];

         if (preservePlaceholders)
         {
            if (ch == '{')
            {
               braceDepth++;
               WriteChar(writer, ch);
               continue;
            }

            if (ch == '}' && braceDepth > 0)
            {
               braceDepth--;
               WriteChar(writer, ch);
               continue;
            }
         }

         if (braceDepth > 0)
         {
            WriteChar(writer, ch);
            continue;
         }

         if (ch == '<')
         {
            inHtmlTag = true;
            WriteChar(writer, ch);
            continue;
         }

         if (inHtmlTag)
         {
            WriteChar(writer, ch);

            if (ch == '>')
            {
               inHtmlTag = false;
            }

            continue;
         }

         var mapped = MapChar(ch);
         WriteChar(writer, mapped);

         if (IsVowel(ch))
         {
            WriteChar(writer, mapped);
         }

         if (char.IsLetter(ch))
         {
            visibleLetters++;
         }
      }

      var padCount = Math.Max(1, visibleLetters / 6);

      if (rightToLeft)
      {
         WriteChars(writer, "]\u202C\u200F");
      }
      else
      {
         WriteChar(writer, ' ');

         for (var i = 0; i < padCount; i++)
         {
            WriteChar(writer, '!');
         }

         WriteChar(writer, ']');
      }
   }

   /// <summary>Transforms <paramref name="source"/> into UTF-8 pseudo-localized bytes directly into <paramref name="writer"/>.</summary>
   public static void WritePseudoLocalizedUtf8(
      IBufferWriter<byte> writer,
      ReadOnlySpan<char> source,
      bool rightToLeft = false,
      bool preservePlaceholders = true)
   {
      ArgumentNullException.ThrowIfNull(writer);

      var temp = CharBufferWriterPool.Rent();

      try
      {
         WritePseudoLocalized(temp, source, rightToLeft, preservePlaceholders);
         var writtenSpan = temp.WrittenSpan;
         var maxBytes = Encoding.UTF8.GetMaxByteCount(writtenSpan.Length);
         var dest = writer.GetSpan(maxBytes);
         var written = Encoding.UTF8.GetBytes(writtenSpan, dest);
         writer.Advance(written);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   /// <summary>Transforms <paramref name="source"/> into a pseudo-localized string.</summary>
   public static string PseudoLocalize(
      ReadOnlySpan<char> source,
      bool rightToLeft = false,
      bool preservePlaceholders = true)
   {
      var temp = CharBufferWriterPool.Rent();

      try
      {
         WritePseudoLocalized(temp, source, rightToLeft, preservePlaceholders);
         return new string(temp.WrittenSpan);
      }
      finally
      {
         CharBufferWriterPool.Return(temp);
      }
   }

   private static char MapChar(char ch)
      => ch switch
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

   private static bool IsVowel(char ch)
      => ch is 'a' or 'e' or 'i' or 'o' or 'u' or 'A' or 'E' or 'I' or 'O' or 'U';

   private static void WriteChar(IBufferWriter<char> writer, char ch)
   {
      var span = writer.GetSpan(1);
      span[0] = ch;
      writer.Advance(1);
   }

   private static void WriteChars(IBufferWriter<char> writer, ReadOnlySpan<char> value)
   {
      if (value.IsEmpty)
      {
         return;
      }

      var span = writer.GetSpan(value.Length);
      value.CopyTo(span);
      writer.Advance(value.Length);
   }
}
