using Beskar.Localization.Contracts.Enums;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Plurals;

/// <summary>
/// Zero-allocation, NativeAOT-safe CLDR TR35 v46+ cardinal and ordinal plural rules engine with O(1) span jump-table dispatch covering 60+ languages.
/// </summary>
public static class CldrPluralRules
{
   private static readonly PluralCategory[] OtherOnly = [PluralCategory.Other];
   private static readonly PluralCategory[] OneOther = [PluralCategory.One, PluralCategory.Other];
   private static readonly PluralCategory[] ZeroOneOther = [PluralCategory.Zero, PluralCategory.One, PluralCategory.Other];
   private static readonly PluralCategory[] OneTwoOther = [PluralCategory.One, PluralCategory.Two, PluralCategory.Other];
   private static readonly PluralCategory[] OneFewOther = [PluralCategory.One, PluralCategory.Few, PluralCategory.Other];
   private static readonly PluralCategory[] OneFewManyOther = [PluralCategory.One, PluralCategory.Few, PluralCategory.Many, PluralCategory.Other];
   private static readonly PluralCategory[] OneTwoFewOther = [PluralCategory.One, PluralCategory.Two, PluralCategory.Few, PluralCategory.Other];
   private static readonly PluralCategory[] FiveCategories = [PluralCategory.One, PluralCategory.Two, PluralCategory.Few, PluralCategory.Many, PluralCategory.Other];
   private static readonly PluralCategory[] AllSixCategories = [PluralCategory.Zero, PluralCategory.One, PluralCategory.Two, PluralCategory.Few, PluralCategory.Many, PluralCategory.Other];

   /// <summary>Selects the CLDR cardinal plural category for a 32-bit integer count without allocation.</summary>
   public static PluralCategory SelectCardinal(ReadOnlySpan<char> locale, int count)
      => SelectCardinal(locale, PluralOperands.FromInt32(count));

   /// <summary>Selects the CLDR cardinal plural category for a 64-bit integer count without allocation.</summary>
   public static PluralCategory SelectCardinal(ReadOnlySpan<char> locale, long count)
      => SelectCardinal(locale, PluralOperands.FromInt64(count));

   /// <summary>Selects the CLDR cardinal plural category for a <see cref="decimal"/> preserving trailing fractional zeros.</summary>
   public static PluralCategory SelectCardinal(ReadOnlySpan<char> locale, decimal count)
      => SelectCardinal(locale, PluralOperands.FromDecimal(count));

   /// <summary>Selects the CLDR cardinal plural category for a <see cref="double"/> value.</summary>
   public static PluralCategory SelectCardinal(ReadOnlySpan<char> locale, double count)
      => SelectCardinal(locale, PluralOperands.FromDouble(count));

   /// <summary>Selects the CLDR cardinal plural category for exact <see cref="PluralOperands"/>.</summary>
   public static PluralCategory SelectCardinal(ReadOnlySpan<char> locale, in PluralOperands op)
   {
      Span<char> norm = stackalloc char[16];
      var lang = ExtractNormalizedLanguage(locale, norm, out var isPtPt);
      var n = op.AbsoluteValue;
      var i = op.IntegerDigits;
      var v = op.VisibleFractionDigitCount;
      var f = op.VisibleFractionDigits;
      var t = op.VisibleFractionDigitsWithoutTrailingZeros;
      var c = op.CompactExponent;

      switch (lang)
      {
         case "en" or "de" or "nl" or "sv" or "da" or "no" or "nb" or "nn"
            or "fi" or "et" or "el" or "bg" or "hu" or "tr" or "af" or "eu"
            or "sq" or "sw" or "ur" or "fy" or "gl" or "yi" or "az" or "kk"
            or "ky" or "uz" or "ne" or "ta" or "te" or "ml" or "pa" or "mn" or "qps":
            return i == 1 && v == 0 ? PluralCategory.One : PluralCategory.Other;

         case "zh" or "ja" or "ko" or "vi" or "th" or "id" or "in" or "ms"
            or "my" or "lo" or "km" or "ka" or "bo" or "dz" or "jv" or "su"
            or "yo" or "ig":
            return PluralCategory.Other;

         case "fr":
            if (i is 0 or 1)
            {
               return PluralCategory.One;
            }

            return (c == 0 && i != 0 && i % 1_000_000 == 0 && v == 0) || c >= 6
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "pt":
            if (isPtPt ? (i == 1 && v == 0) : (i is 0 or 1))
            {
               return PluralCategory.One;
            }

            return (c == 0 && i != 0 && i % 1_000_000 == 0 && v == 0) || c >= 6
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "es":
            if (n == 1.0)
            {
               return PluralCategory.One;
            }

            return (c == 0 && i != 0 && i % 1_000_000 == 0 && v == 0) || c >= 6
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "it" or "ca":
            if (i == 1 && v == 0)
            {
               return PluralCategory.One;
            }

            return (c == 0 && i != 0 && i % 1_000_000 == 0 && v == 0) || c >= 6
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "ru" or "uk":
            return SelectEastSlavic(i, v);

         case "be":
            return IsWholeNumber(op) ? SelectEastSlavic(i, 0) : PluralCategory.Other;

         case "pl":
            return SelectPolish(i, v);

         case "cs" or "sk":
            if (v != 0)
            {
               return PluralCategory.Many;
            }

            return i switch
            {
               1 => PluralCategory.One,
               >= 2 and <= 4 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "hr" or "sr" or "bs":
            return SelectSouthSlavic(i, v, f);

         case "sl":
            if (v != 0)
            {
               return PluralCategory.Few;
            }

            return (i % 100) switch
            {
               1 => PluralCategory.One,
               2 => PluralCategory.Two,
               3 or 4 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "ar":
            return SelectArabic(n, i, IsWholeNumber(op));

         case "he" or "iw":
            if ((i == 1 && v == 0) || (i == 0 && v != 0))
            {
               return PluralCategory.One;
            }

            return i == 2 && v == 0 ? PluralCategory.Two : PluralCategory.Other;

         case "lt":
            if (f != 0)
            {
               return PluralCategory.Many;
            }

            if (IsWholeNumber(op))
            {
               var mod10 = i % 10;
               var mod100 = i % 100;

               if (mod10 == 1 && mod100 is not (>= 11 and <= 19))
               {
                  return PluralCategory.One;
               }

               if (mod10 is >= 2 and <= 9 && mod100 is not (>= 11 and <= 19))
               {
                  return PluralCategory.Few;
               }
            }

            return PluralCategory.Other;

         case "lv":
            return SelectLatvian(i, v, f, IsWholeNumber(op));

         case "ro":
            if (i == 1 && v == 0)
            {
               return PluralCategory.One;
            }

            if (v != 0 || n == 0.0 || (IsWholeNumber(op) && i != 1 && i % 100 is >= 1 and <= 19))
            {
               return PluralCategory.Few;
            }

            return PluralCategory.Other;

         case "ga":
            if (n == 1.0)
            {
               return PluralCategory.One;
            }

            if (n == 2.0)
            {
               return PluralCategory.Two;
            }

            if (IsWholeNumber(op))
            {
               if (i is >= 3 and <= 6)
               {
                  return PluralCategory.Few;
               }

               if (i is >= 7 and <= 10)
               {
                  return PluralCategory.Many;
               }
            }

            return PluralCategory.Other;

         case "cy":
            return n switch
            {
               0.0 => PluralCategory.Zero,
               1.0 => PluralCategory.One,
               2.0 => PluralCategory.Two,
               3.0 => PluralCategory.Few,
               6.0 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "gd":
            if (n is 1.0 or 11.0)
            {
               return PluralCategory.One;
            }

            if (n is 2.0 or 12.0)
            {
               return PluralCategory.Two;
            }

            return IsWholeNumber(op) && ((i is >= 3 and <= 10) || (i is >= 13 and <= 19))
               ? PluralCategory.Few
               : PluralCategory.Other;

         case "mt":
            if (n == 1.0)
            {
               return PluralCategory.One;
            }

            if (n == 2.0)
            {
               return PluralCategory.Two;
            }

            if (n == 0.0 || (IsWholeNumber(op) && i % 100 is >= 3 and <= 10))
            {
               return PluralCategory.Few;
            }

            return IsWholeNumber(op) && i % 100 is >= 11 and <= 19
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "is":
            return (t == 0 && i % 10 == 1 && i % 100 != 11) || (t % 10 == 1 && t % 100 != 11)
               ? PluralCategory.One
               : PluralCategory.Other;

         case "mk":
            return (v == 0 && i % 10 == 1 && i % 100 != 11) || (f % 10 == 1 && f % 100 != 11)
               ? PluralCategory.One
               : PluralCategory.Other;

         case "hi" or "fa" or "bn" or "gu" or "kn" or "mr" or "zu" or "am" or "as":
            return i == 0 || n == 1.0 ? PluralCategory.One : PluralCategory.Other;

         case "fil" or "tl":
            return (v == 0 && i is 1 or 2 or 3)
               || (v == 0 && i % 10 is not (4 or 6 or 9))
               || (v != 0 && f % 10 is not (4 or 6 or 9))
               ? PluralCategory.One
               : PluralCategory.Other;

         default:
            return i == 1 && v == 0 ? PluralCategory.One : PluralCategory.Other;
      }
   }

   /// <summary>Selects the CLDR ordinal plural category for a 32-bit integer rank without allocation.</summary>
   public static PluralCategory SelectOrdinal(ReadOnlySpan<char> locale, int rank)
      => SelectOrdinal(locale, PluralOperands.FromInt32(rank));

   /// <summary>Selects the CLDR ordinal plural category for a 64-bit integer rank without allocation.</summary>
   public static PluralCategory SelectOrdinal(ReadOnlySpan<char> locale, long rank)
      => SelectOrdinal(locale, PluralOperands.FromInt64(rank));

   /// <summary>Selects the CLDR ordinal plural category for a <see cref="decimal"/> rank.</summary>
   public static PluralCategory SelectOrdinal(ReadOnlySpan<char> locale, decimal rank)
      => SelectOrdinal(locale, PluralOperands.FromDecimal(rank));

   /// <summary>Selects the CLDR ordinal plural category for a <see cref="double"/> rank.</summary>
   public static PluralCategory SelectOrdinal(ReadOnlySpan<char> locale, double rank)
      => SelectOrdinal(locale, PluralOperands.FromDouble(rank));

   /// <summary>Selects the CLDR ordinal plural category for exact <see cref="PluralOperands"/>.</summary>
   public static PluralCategory SelectOrdinal(ReadOnlySpan<char> locale, in PluralOperands op)
   {
      Span<char> norm = stackalloc char[16];
      var lang = ExtractNormalizedLanguage(locale, norm, out _);
      var i = op.IntegerDigits;
      var whole = IsWholeNumber(op);

      switch (lang)
      {
         case "en" or "qps":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            var mod10 = i % 10;
            var mod100 = i % 100;

            if (mod10 == 1 && mod100 != 11)
            {
               return PluralCategory.One;
            }

            if (mod10 == 2 && mod100 != 12)
            {
               return PluralCategory.Two;
            }

            return mod10 == 3 && mod100 != 13 ? PluralCategory.Few : PluralCategory.Other;

         case "fr" or "ga" or "hy" or "lo" or "ms" or "ro" or "fil" or "tl" or "vi":
            return whole && i == 1 ? PluralCategory.One : PluralCategory.Other;

         case "sv":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return (i % 10 is 1 or 2) && i % 100 is not (11 or 12) ? PluralCategory.One : PluralCategory.Other;

         case "it":
            return whole && i is 8 or 11 or 80 or 800 ? PluralCategory.Many : PluralCategory.Other;

         case "cy":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return i switch
            {
               0 or 7 or 8 or 9 => PluralCategory.Zero,
               1 => PluralCategory.One,
               2 => PluralCategory.Two,
               3 or 4 => PluralCategory.Few,
               5 or 6 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "hu":
            return whole && i is 1 or 5 ? PluralCategory.One : PluralCategory.Other;

         case "ca":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return i switch
            {
               1 or 3 => PluralCategory.One,
               2 => PluralCategory.Two,
               4 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "uk":
            return whole && i % 10 == 3 && i % 100 != 13 ? PluralCategory.Few : PluralCategory.Other;

         case "ka":
            if (i == 1)
            {
               return PluralCategory.One;
            }

            var kaMod100 = i % 100;
            return i == 0 || (kaMod100 is >= 2 and <= 20) || kaMod100 is 40 or 60 or 80
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "mk":
            var mkMod10 = i % 10;
            var mkMod100 = i % 100;

            if (mkMod10 == 1 && mkMod100 != 11)
            {
               return PluralCategory.One;
            }

            if (mkMod10 == 2 && mkMod100 != 12)
            {
               return PluralCategory.Two;
            }

            return mkMod10 is 7 or 8 && mkMod100 is not (17 or 18) ? PluralCategory.Many : PluralCategory.Other;

         case "sq":
            if (whole && i == 1)
            {
               return PluralCategory.One;
            }

            return whole && i % 10 == 4 && i % 100 != 14 ? PluralCategory.Many : PluralCategory.Other;

         case "hi" or "gu":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return i switch
            {
               1 => PluralCategory.One,
               2 or 3 => PluralCategory.Two,
               4 => PluralCategory.Few,
               6 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "mr":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return i switch
            {
               1 => PluralCategory.One,
               2 or 3 => PluralCategory.Two,
               4 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "bn" or "as":
            if (!whole)
            {
               return PluralCategory.Other;
            }

            return i switch
            {
               1 or 5 or 7 or 8 or 9 or 10 => PluralCategory.One,
               2 or 3 => PluralCategory.Two,
               4 => PluralCategory.Few,
               6 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "kk":
            return whole && (i % 10 is 6 or 9 || (i % 10 == 0 && i != 0))
               ? PluralCategory.Many
               : PluralCategory.Other;

         case "az":
            var azMod10 = i % 10;
            var azMod100 = i % 100;
            var azMod1000 = i % 1000;

            if (azMod10 is 1 or 2 or 5 or 7 or 8 || azMod100 is 20 or 50 or 70 or 80)
            {
               return PluralCategory.One;
            }

            if (azMod10 is 3 or 4 || azMod1000 is 100 or 200 or 300 or 400 or 500 or 600 or 700 or 800 or 900)
            {
               return PluralCategory.Few;
            }

            return i == 0 || azMod10 == 6 || azMod100 is 40 or 60 or 90 ? PluralCategory.Many : PluralCategory.Other;

         default:
            return PluralCategory.Other;
      }
   }

   /// <summary>Returns the CLDR cardinal plural categories required for complete translations in <paramref name="locale"/>.</summary>
   public static ReadOnlySpan<PluralCategory> GetRequiredCardinalCategories(ReadOnlySpan<char> locale)
   {
      Span<char> norm = stackalloc char[16];
      var lang = ExtractNormalizedLanguage(locale, norm, out _);

      return lang switch
      {
         "zh" or "ja" or "ko" or "vi" or "th" or "id" or "in" or "ms" or "my" or "lo" or "km" or "ka" => OtherOnly,
         "ar" or "cy" => AllSixCategories,
         "ga" or "mt" => FiveCategories,
         "ru" or "uk" or "be" or "pl" or "cs" or "sk" or "lt" => OneFewManyOther,
         "sl" or "gd" => OneTwoFewOther,
         "hr" or "sr" or "bs" or "ro" => OneFewOther,
         "he" or "iw" => OneTwoOther,
         "lv" => ZeroOneOther,
         _ => OneOther
      };
   }

   /// <summary>Maps a GNU Gettext <c>msgstr[index]</c> plural slot to its CLDR <see cref="PluralCategory"/> for <paramref name="locale"/>.</summary>
   public static PluralCategory MapGettextPluralIndex(ReadOnlySpan<char> locale, int pluralIndex, int totalForms)
   {
      if (totalForms <= 1)
      {
         return PluralCategory.Other;
      }

      Span<char> norm = stackalloc char[16];
      var lang = ExtractNormalizedLanguage(locale, norm, out _);

      switch (lang)
      {
         case "ar" when totalForms >= 6:
            return pluralIndex switch
            {
               0 => PluralCategory.Zero,
               1 => PluralCategory.One,
               2 => PluralCategory.Two,
               3 => PluralCategory.Few,
               4 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "pl" or "ru" or "uk" or "be" or "cs" or "sk" when totalForms >= 3:
            return pluralIndex switch
            {
               0 => PluralCategory.One,
               1 => PluralCategory.Few,
               2 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         case "sl" when totalForms >= 4:
            return pluralIndex switch
            {
               0 => PluralCategory.One,
               1 => PluralCategory.Two,
               2 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "hr" or "sr" or "bs" or "ro" when totalForms >= 3:
            return pluralIndex switch
            {
               0 => PluralCategory.One,
               1 => PluralCategory.Few,
               _ => PluralCategory.Other
            };

         case "ga" when totalForms >= 5:
            return pluralIndex switch
            {
               0 => PluralCategory.One,
               1 => PluralCategory.Two,
               2 => PluralCategory.Few,
               3 => PluralCategory.Many,
               _ => PluralCategory.Other
            };

         default:
            return pluralIndex == 0 ? PluralCategory.One : PluralCategory.Other;
      }
   }

   private static PluralCategory SelectEastSlavic(ulong i, int v)
   {
      if (v != 0)
      {
         return PluralCategory.Other;
      }

      var mod10 = i % 10;
      var mod100 = i % 100;

      if (mod10 == 1 && mod100 != 11)
      {
         return PluralCategory.One;
      }

      if (mod10 is >= 2 and <= 4 && mod100 is not (>= 12 and <= 14))
      {
         return PluralCategory.Few;
      }

      if (mod10 == 0 || mod10 is >= 5 and <= 9 || mod100 is >= 11 and <= 14)
      {
         return PluralCategory.Many;
      }

      return PluralCategory.Other;
   }

   private static PluralCategory SelectPolish(ulong i, int v)
   {
      if (v != 0)
      {
         return PluralCategory.Other;
      }

      if (i == 1)
      {
         return PluralCategory.One;
      }

      var mod10 = i % 10;
      var mod100 = i % 100;

      if (mod10 is >= 2 and <= 4 && mod100 is not (>= 12 and <= 14))
      {
         return PluralCategory.Few;
      }

      if ((i != 1 && mod10 is 0 or 1) || mod10 is >= 5 and <= 9 || mod100 is >= 12 and <= 14)
      {
         return PluralCategory.Many;
      }

      return PluralCategory.Other;
   }

   private static PluralCategory SelectSouthSlavic(ulong i, int v, ulong f)
   {
      var iMod10 = i % 10;
      var iMod100 = i % 100;
      var fMod10 = f % 10;
      var fMod100 = f % 100;

      if ((v == 0 && iMod10 == 1 && iMod100 != 11) || (fMod10 == 1 && fMod100 != 11))
      {
         return PluralCategory.One;
      }

      if ((v == 0 && iMod10 is >= 2 and <= 4 && iMod100 is not (>= 12 and <= 14))
         || (fMod10 is >= 2 and <= 4 && fMod100 is not (>= 12 and <= 14)))
      {
         return PluralCategory.Few;
      }

      return PluralCategory.Other;
   }

   private static PluralCategory SelectArabic(double n, ulong i, bool isWhole)
   {
      if (n == 0.0)
      {
         return PluralCategory.Zero;
      }

      if (n == 1.0)
      {
         return PluralCategory.One;
      }

      if (n == 2.0)
      {
         return PluralCategory.Two;
      }

      if (isWhole)
      {
         var mod100 = i % 100;

         if (mod100 is >= 3 and <= 10)
         {
            return PluralCategory.Few;
         }

         if (mod100 is >= 11 and <= 99)
         {
            return PluralCategory.Many;
         }
      }

      return PluralCategory.Other;
   }

   private static PluralCategory SelectLatvian(ulong i, int v, ulong f, bool whole)
   {
      var mod10 = i % 10;
      var mod100 = i % 100;

      if ((whole && (mod10 == 0 || mod100 is >= 11 and <= 19))
         || (v == 2 && f % 100 is >= 11 and <= 19))
      {
         return PluralCategory.Zero;
      }

      if ((whole && mod10 == 1 && mod100 != 11)
         || (v == 2 && f % 10 == 1 && f % 100 != 11)
         || (v != 2 && f % 10 == 1))
      {
         return PluralCategory.One;
      }

      return PluralCategory.Other;
   }

   private static bool IsWholeNumber(in PluralOperands op)
      => op.VisibleFractionDigitCountWithoutTrailingZeros == 0;

   private static ReadOnlySpan<char> ExtractNormalizedLanguage(
      ReadOnlySpan<char> locale,
      Span<char> buffer,
      out bool isPtPt)
   {
      isPtPt = false;
      var trimmed = locale.Trim();

      if (trimmed.IsEmpty)
      {
         return [];
      }

      if (trimmed.Length >= 5
         && (trimmed[0] is 'p' or 'P')
         && (trimmed[1] is 't' or 'T')
         && (trimmed[2] is '-' or '_')
         && (trimmed[3] is 'p' or 'P')
         && (trimmed[4] is 't' or 'T')
         && (trimmed.Length == 5 || trimmed[5] is '-' or '_'))
      {
         isPtPt = true;
      }

      var primary = LocaleTagNormalizer.GetPrimaryLanguage(trimmed);
      var len = Math.Min(primary.Length, buffer.Length);

      for (var i = 0; i < len; i++)
      {
         buffer[i] = char.ToLowerInvariant(primary[i]);
      }

      return buffer[..len];
   }
}
