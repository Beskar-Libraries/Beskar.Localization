using System.Buffers;
using System.Globalization;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// CLDR TR35 plural operands (<c>n</c>, <c>i</c>, <c>v</c>, <c>w</c>, <c>f</c>, <c>t</c>, <c>c</c>/<c>e</c>) supporting exact integer, decimal, and formatted numeric plural resolution.
/// </summary>
public readonly record struct PluralOperands(
   double AbsoluteValue,
   ulong IntegerDigits,
   int VisibleFractionDigitCount,
   int VisibleFractionDigitCountWithoutTrailingZeros,
   ulong VisibleFractionDigits,
   ulong VisibleFractionDigitsWithoutTrailingZeros,
   int CompactExponent = 0)
{
   private static readonly SearchValues<char> ExponentChars = SearchValues.Create("cCeE");

   /// <summary>Gets whether the number has zero visible fractional digits (<c>v == 0</c>).</summary>
   public bool IsInteger => VisibleFractionDigitCount == 0;

   /// <summary>Creates exact CLDR operands from a 32-bit signed integer with zero allocation.</summary>
   public static PluralOperands FromInt32(int value)
   {
      var abs = value == int.MinValue ? 2147483648UL : (ulong)Math.Abs(value);
      return new PluralOperands(abs, abs, 0, 0, 0, 0, 0);
   }

   /// <summary>Creates exact CLDR operands from a 64-bit signed integer with zero allocation.</summary>
   public static PluralOperands FromInt64(long value)
   {
      var abs = value == long.MinValue ? 9223372036854775808UL : (ulong)Math.Abs(value);
      return new PluralOperands(abs, abs, 0, 0, 0, 0, 0);
   }

   /// <summary>Creates exact CLDR operands from a 64-bit unsigned integer with zero allocation.</summary>
   public static PluralOperands FromUInt64(ulong value)
      => new(value, value, 0, 0, 0, 0, 0);

   /// <summary>Creates exact CLDR operands from a <see cref="decimal"/> preserving its scale (trailing fractional zeros).</summary>
   public static PluralOperands FromDecimal(decimal value)
   {
      Span<char> buffer = stackalloc char[40];

      if (value.TryFormat(buffer, out var written, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture)
         && TryParse(buffer[..written], out var operands))
      {
         return operands;
      }

      var abs = Math.Abs((double)value);
      var intPart = (ulong)Math.Truncate(abs);
      return new PluralOperands(abs, intPart, 0, 0, 0, 0, 0);
   }

   /// <summary>Creates CLDR operands from a <see cref="double"/> value.</summary>
   public static PluralOperands FromDouble(double value)
   {
      if (!double.IsFinite(value))
      {
         return new PluralOperands(0.0, 0, 0, 0, 0, 0, 0);
      }

      Span<char> buffer = stackalloc char[48];

      if (value.TryFormat(buffer, out var written, "G15", CultureInfo.InvariantCulture))
      {
         var formatted = buffer[..written];

         if (TryParse(formatted, out var operands))
         {
            return operands;
         }

         if (TryParseNegativeScientific(formatted, Math.Abs(value), out operands))
         {
            return operands;
         }
      }

      var abs = Math.Abs(value);
      var intPart = abs >= ulong.MaxValue ? ulong.MaxValue : (ulong)Math.Truncate(abs);
      return new PluralOperands(abs, intPart, 0, 0, 0, 0, 0);
   }

   /// <summary>
   /// Parses a formatted numeric string (for example, <c>"1.0"</c>, <c>"-2.50"</c>, <c>"1000000"</c>, or <c>"1c6"</c>)
   /// into exact CLDR TR35 operands preserving visible trailing zeros.
   /// </summary>
   public static bool TryParse(ReadOnlySpan<char> text, out PluralOperands operands)
   {
      var span = text.Trim();

      if (span.IsEmpty)
      {
         operands = default;
         return false;
      }

      if (span[0] is '+' or '-')
      {
         span = span[1..];

         if (span.IsEmpty)
         {
            operands = default;
            return false;
         }
      }

      var compactExponent = 0;
      var expIndex = span.IndexOfAny(ExponentChars);

      if (expIndex >= 0)
      {
         var expSlice = span[(expIndex + 1)..];

         if (!int.TryParse(expSlice, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out compactExponent)
            || compactExponent < 0
            || compactExponent > 18)
         {
            operands = default;
            return false;
         }

         span = span[..expIndex];

         if (span.IsEmpty)
         {
            operands = default;
            return false;
         }
      }

      var dotIndex = span.IndexOf('.');
      ReadOnlySpan<char> intSpan;
      ReadOnlySpan<char> fracSpan;

      if (dotIndex >= 0)
      {
         intSpan = span[..dotIndex];
         fracSpan = span[(dotIndex + 1)..];

         if (fracSpan.IndexOf('.') >= 0)
         {
            operands = default;
            return false;
         }
      }
      else
      {
         intSpan = span;
         fracSpan = [];
      }

      if ((intSpan.IsEmpty && fracSpan.IsEmpty) || !AreAllAsciiDigits(intSpan) || !AreAllAsciiDigits(fracSpan))
      {
         operands = default;
         return false;
      }

      Span<char> scaledInt = stackalloc char[32];
      var scaledIntLen = 0;
      ReadOnlySpan<char> effectiveFrac;

      if (compactExponent > 0)
      {
         for (var idx = 0; idx < intSpan.Length && scaledIntLen < scaledInt.Length; idx++)
         {
            scaledInt[scaledIntLen++] = intSpan[idx];
         }

         var shiftFromFrac = Math.Min(compactExponent, fracSpan.Length);

         for (var idx = 0; idx < shiftFromFrac && scaledIntLen < scaledInt.Length; idx++)
         {
            scaledInt[scaledIntLen++] = fracSpan[idx];
         }

         var remainingZeros = compactExponent - shiftFromFrac;

         for (var idx = 0; idx < remainingZeros && scaledIntLen < scaledInt.Length; idx++)
         {
            scaledInt[scaledIntLen++] = '0';
         }

         effectiveFrac = fracSpan[shiftFromFrac..];
      }
      else
      {
         effectiveFrac = fracSpan;
      }

      var finalIntSpan = compactExponent > 0 ? scaledInt[..scaledIntLen] : intSpan;
      ulong intDigits = 0;

      if (!finalIntSpan.IsEmpty && !ulong.TryParse(finalIntSpan, NumberStyles.None, CultureInfo.InvariantCulture, out intDigits))
      {
         intDigits = ulong.MaxValue;
      }

      var v = effectiveFrac.Length;
      ulong f = 0;

      if (v > 0)
      {
         var fSlice = v > 18 ? effectiveFrac[..18] : effectiveFrac;

         if (!ulong.TryParse(fSlice, NumberStyles.None, CultureInfo.InvariantCulture, out f))
         {
            f = 0;
         }
      }

      var trimmedFrac = effectiveFrac;

      while (!trimmedFrac.IsEmpty && trimmedFrac[^1] == '0')
      {
         trimmedFrac = trimmedFrac[..^1];
      }

      var w = trimmedFrac.Length;
      ulong t = 0;
      var tScale = 0;

      if (w > 0)
      {
         var tSlice = w > 18 ? trimmedFrac[..18] : trimmedFrac;
         tScale = tSlice.Length;

         if (!ulong.TryParse(tSlice, NumberStyles.None, CultureInfo.InvariantCulture, out t))
         {
            t = 0;
         }
      }

      double absValue = intDigits;

      if (tScale > 0)
      {
         absValue += t / Math.Pow(10.0, tScale);
      }

      operands = new PluralOperands(absValue, intDigits, v, w, f, t, compactExponent);
      return true;
   }

   private static bool TryParseNegativeScientific(ReadOnlySpan<char> formatted, double absValue, out PluralOperands operands)
   {
      var span = formatted;

      if (!span.IsEmpty && span[0] is '+' or '-')
      {
         span = span[1..];
      }

      var expIndex = span.IndexOfAny('e', 'E');

      if (expIndex <= 0
         || !int.TryParse(span[(expIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var exponent)
         || exponent >= 0)
      {
         operands = default;
         return false;
      }

      var mantissa = span[..expIndex];
      var shift = -exponent;

      if (shift <= 32)
      {
         Span<char> expanded = stackalloc char[64];
         var pos = 0;
         expanded[pos++] = '0';
         expanded[pos++] = '.';

         for (var z = 1; z < shift && pos < expanded.Length; z++)
         {
            expanded[pos++] = '0';
         }

         for (var m = 0; m < mantissa.Length && pos < expanded.Length; m++)
         {
            if (mantissa[m] != '.')
            {
               expanded[pos++] = mantissa[m];
            }
         }

         if (TryParse(expanded[..pos], out operands))
         {
            return true;
         }
      }

      operands = new PluralOperands(absValue, 0, shift, shift, 1, 1, 0);
      return true;
   }

   private static bool AreAllAsciiDigits(ReadOnlySpan<char> span)
   {
      for (var i = 0; i < span.Length; i++)
      {
         if (span[i] is < '0' or > '9')
         {
            return false;
         }
      }

      return true;
   }
}
