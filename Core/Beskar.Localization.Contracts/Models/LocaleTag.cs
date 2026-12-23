using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using Beskar.Localization.Contracts.Enums;

namespace Beskar.Localization.Contracts.Models;

/// <summary>
/// Immutable, canonicalized BCP-47 locale tag with zero-reflection parsing, parent fallback, and text direction metadata.
/// </summary>
public readonly struct LocaleTag
   : IEquatable<LocaleTag>,
     IComparable<LocaleTag>,
     ISpanFormattable,
     IUtf8SpanFormattable,
     ISpanParsable<LocaleTag>
{
   /// <summary>Maximum allowed length of a BCP-47 locale tag.</summary>
   public const int MaxLength = 64;

   private const int MaxSubtags = 8;

   private readonly string? _canonical;
   private readonly string? _normalized;
   private readonly byte _languageLength;
   private readonly byte _scriptStart;
   private readonly byte _scriptLength;
   private readonly byte _regionStart;
   private readonly byte _regionLength;
   private readonly TextDirection _direction;

   /// <summary>Gets an empty/uninitialized locale tag.</summary>
   public static LocaleTag Empty => default;

   /// <summary>Gets the canonical English (<c>"en"</c>) locale tag.</summary>
   public static LocaleTag English { get; } = Parse("en", CultureInfo.InvariantCulture);

   /// <summary>Gets whether this locale tag is empty or uninitialized.</summary>
   public bool IsEmpty => string.IsNullOrEmpty(_canonical);

   /// <summary>Gets the canonical BCP-47 tag (for example, <c>"zh-Hans-CN"</c> or <c>"en-US"</c>).</summary>
   public string Canonical => _canonical ?? string.Empty;

   /// <summary>Gets the lowercase normalized BCP-47 tag (for example, <c>"zh-hans-cn"</c> or <c>"en-us"</c>).</summary>
   public string Normalized => _normalized ?? string.Empty;

   /// <summary>Gets the primary language subtag slice (for example, <c>"zh"</c> or <c>"en"</c>).</summary>
   public ReadOnlySpan<char> Language => _languageLength == 0 ? [] : Canonical.AsSpan(0, _languageLength);

   /// <summary>Gets the optional 4-letter ISO 15924 script subtag slice (for example, <c>"Hans"</c>).</summary>
   public ReadOnlySpan<char> Script => _scriptLength == 0 ? [] : Canonical.AsSpan(_scriptStart, _scriptLength);

   /// <summary>Gets the optional ISO 3166-1 / UN M.49 region subtag slice (for example, <c>"US"</c> or <c>"419"</c>).</summary>
   public ReadOnlySpan<char> Region => _regionLength == 0 ? [] : Canonical.AsSpan(_regionStart, _regionLength);

   /// <summary>Gets the writing direction (<see cref="TextDirection.LeftToRight"/> or <see cref="TextDirection.RightToLeft"/>) for this locale.</summary>
   public TextDirection Direction => _direction;

   /// <summary>Gets whether this locale uses a right-to-left script.</summary>
   public bool IsRightToLeft => _direction == TextDirection.RightToLeft;

   /// <summary>Gets whether this locale represents a synthetic pseudo-localization tag (<c>qps-ploc</c>, <c>qps-plocm</c>, <c>en-XA</c>, or <c>ar-XB</c>).</summary>
   public bool IsPseudoLocale => Normalized is "qps-ploc" or "qps-plocm" or "en-xa" or "ar-xb";

   /// <summary>Gets the HTML <c>dir</c> attribute value (<c>"rtl"</c> or <c>"ltr"</c>).</summary>
   public string HtmlDirection => _direction == TextDirection.RightToLeft ? "rtl" : "ltr";

   /// <summary>Gets whether this locale has a parent tag by stripping the trailing BCP-47 subtag.</summary>
   public bool HasParent => !IsEmpty && HasValidParentSlice(Canonical.AsSpan());

   private LocaleTag(
      string canonical,
      string normalized,
      byte languageLength,
      byte scriptStart,
      byte scriptLength,
      byte regionStart,
      byte regionLength,
      TextDirection direction)
   {
      _canonical = canonical;
      _normalized = normalized;
      _languageLength = languageLength;
      _scriptStart = scriptStart;
      _scriptLength = scriptLength;
      _regionStart = regionStart;
      _regionLength = regionLength;
      _direction = direction;
   }

   /// <summary>Returns the immediate BCP-47 parent locale tag (for example, <c>zh-Hans-CN</c> to <c>zh-Hans</c>, or <c>en-u-ca</c> to <c>en</c>), or <see cref="Empty"/> when none exists.</summary>
   public LocaleTag GetParent()
   {
      if (IsEmpty)
      {
         return Empty;
      }

      var slice = Canonical.AsSpan();
      var dash = slice.LastIndexOf('-');

      if (dash <= 0)
      {
         return Empty;
      }

      slice = slice[..dash];

      while (slice.Length > 2 && slice[^2] == '-')
      {
         slice = slice[..^2];
      }

      return TryParse(slice, CultureInfo.InvariantCulture, out var parent) ? parent : Empty;
   }

   /// <summary>Parses a BCP-47 locale tag or throws <see cref="FormatException"/> when invalid.</summary>
   public static LocaleTag Parse(string s)
      => Parse(s, CultureInfo.InvariantCulture);

   /// <summary>Parses a BCP-47 locale tag or throws <see cref="FormatException"/> when invalid.</summary>
   public static LocaleTag Parse(string s, IFormatProvider? provider)
   {
      ArgumentNullException.ThrowIfNull(s);
      return Parse(s.AsSpan(), provider);
   }

   /// <summary>Parses a BCP-47 locale tag span or throws <see cref="FormatException"/> when invalid.</summary>
   public static LocaleTag Parse(ReadOnlySpan<char> s, IFormatProvider? provider = null)
   {
      if (!TryParse(s, provider, out var result))
      {
         throw new FormatException($"Invalid BCP-47 locale tag: '{s.ToString()}'.");
      }

      return result;
   }

   /// <summary>Attempts to parse a BCP-47 locale tag string into a canonicalized <see cref="LocaleTag"/>.</summary>
   public static bool TryParse([NotNullWhen(true)] string? s, out LocaleTag result)
      => TryParse(s, CultureInfo.InvariantCulture, out result);

   /// <summary>Attempts to parse a BCP-47 locale tag string into a canonicalized <see cref="LocaleTag"/>.</summary>
   public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out LocaleTag result)
   {
      if (s is null)
      {
         result = Empty;
         return false;
      }

      return TryParse(s.AsSpan(), provider, out result);
   }

   /// <summary>Attempts to parse a BCP-47 locale tag span into a canonicalized <see cref="LocaleTag"/>.</summary>
   public static bool TryParse(ReadOnlySpan<char> s, out LocaleTag result)
      => TryParse(s, CultureInfo.InvariantCulture, out result);

   /// <summary>Attempts to parse a BCP-47 locale tag span into a canonicalized <see cref="LocaleTag"/>.</summary>
   public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, out LocaleTag result)
   {
      var start = 0;
      var end = s.Length;

      while (start < end && (s[start] == ' ' || s[start] == '\t'))
      {
         start++;
      }

      while (end > start && (s[end - 1] == ' ' || s[end - 1] == '\t'))
      {
         end--;
      }

      var trimmed = s[start..end];

      if (trimmed.IsEmpty || trimmed.Length > MaxLength)
      {
         result = Empty;
         return false;
      }

      Span<char> canonicalBuf = stackalloc char[MaxLength];
      Span<char> normalizedBuf = stackalloc char[MaxLength];

      var outPos = 0;
      var subtagIndex = 0;
      var inPrivateOrExtension = false;
      var inPrivateUse = false;
      var lastWasSingleton = false;
      byte languageLength = 0;
      byte scriptStart = 0;
      byte scriptLength = 0;
      byte regionStart = 0;
      byte regionLength = 0;

      var remaining = trimmed;

      while (!remaining.IsEmpty)
      {
         if (subtagIndex >= MaxSubtags)
         {
            result = Empty;
            return false;
         }

         var sep = remaining.IndexOfAny('-', '_');
         ReadOnlySpan<char> subtag;

         if (sep >= 0)
         {
            subtag = remaining[..sep];
            remaining = remaining[(sep + 1)..];

            if (remaining.IsEmpty)
            {
               result = Empty;
               return false;
            }
         }
         else
         {
            subtag = remaining;
            remaining = [];
         }

         if (subtag.IsEmpty || subtag.Length > 8 || !IsValidAsciiSubtag(subtag))
         {
            result = Empty;
            return false;
         }

         if (subtagIndex == 0)
         {
            if (subtag.Length is < 2 or > 8 || !IsAllAsciiLetters(subtag))
            {
               if (!(subtag.Length == 1 && (subtag[0] == 'x' || subtag[0] == 'X')))
               {
                  result = Empty;
                  return false;
               }

               inPrivateOrExtension = true;
               inPrivateUse = true;
               lastWasSingleton = true;
            }
            else
            {
               lastWasSingleton = false;
            }
         }
         else if (inPrivateUse)
         {
            lastWasSingleton = false;
         }
         else
         {
            if (subtag.Length == 1 && lastWasSingleton)
            {
               result = Empty;
               return false;
            }

            if (subtag.Length == 1)
            {
               lastWasSingleton = true;
               inPrivateOrExtension = true;

               if (subtag[0] is 'x' or 'X')
               {
                  inPrivateUse = true;
               }
            }
            else
            {
               lastWasSingleton = false;
            }
         }

         if (outPos > 0)
         {
            canonicalBuf[outPos] = '-';
            normalizedBuf[outPos] = '-';
            outPos++;
         }

         var subtagStart = outPos;

         if (subtagIndex == 0)
         {
            WriteLower(subtag, canonicalBuf.Slice(outPos, subtag.Length));
            WriteLower(subtag, normalizedBuf.Slice(outPos, subtag.Length));
            languageLength = (byte)subtag.Length;
         }
         else if (!inPrivateOrExtension && subtag.Length == 1)
         {
            inPrivateOrExtension = true;
            WriteLower(subtag, canonicalBuf.Slice(outPos, subtag.Length));
            WriteLower(subtag, normalizedBuf.Slice(outPos, subtag.Length));
         }
         else if (!inPrivateOrExtension && scriptLength == 0 && regionLength == 0 && subtag.Length == 4 && IsAllAsciiLetters(subtag))
         {
            canonicalBuf[outPos] = char.ToUpperInvariant(subtag[0]);
            WriteLower(subtag[1..], canonicalBuf.Slice(outPos + 1, 3));
            WriteLower(subtag, normalizedBuf.Slice(outPos, 4));
            scriptStart = (byte)subtagStart;
            scriptLength = 4;
         }
         else if (!inPrivateOrExtension && regionLength == 0 && ((subtag.Length == 2 && IsAllAsciiLetters(subtag)) || (subtag.Length == 3 && IsAllAsciiDigits(subtag))))
         {
            WriteUpper(subtag, canonicalBuf.Slice(outPos, subtag.Length));
            WriteLower(subtag, normalizedBuf.Slice(outPos, subtag.Length));
            regionStart = (byte)subtagStart;
            regionLength = (byte)subtag.Length;
         }
         else
         {
            WriteLower(subtag, canonicalBuf.Slice(outPos, subtag.Length));
            WriteLower(subtag, normalizedBuf.Slice(outPos, subtag.Length));
         }

         outPos += subtag.Length;
         subtagIndex++;
      }

      if (lastWasSingleton)
      {
         result = Empty;
         return false;
      }

      var canonicalSpan = canonicalBuf[..outPos];
      var normalizedSpan = normalizedBuf[..outPos];

      var langSlice = normalizedSpan[..languageLength];
      var scriptSlice = scriptLength == 0 ? [] : normalizedSpan.Slice(scriptStart, scriptLength);
      var direction = ResolveDirection(langSlice, scriptSlice, normalizedSpan);

      var canonical = new string(canonicalSpan);
      var normalized = canonicalSpan.SequenceEqual(normalizedSpan) ? canonical : new string(normalizedSpan);

      result = new LocaleTag(
         canonical,
         normalized,
         languageLength,
         scriptStart,
         scriptLength,
         regionStart,
         regionLength,
         direction);

      return true;
   }

   /// <summary>Resolves the <see cref="TextDirection"/> for a lowercase language and optional lowercase script subtag.</summary>
   public static TextDirection ResolveDirection(
      ReadOnlySpan<char> normalizedLanguage,
      ReadOnlySpan<char> normalizedScript = default,
      ReadOnlySpan<char> fullNormalized = default)
   {
      if (!normalizedScript.IsEmpty)
      {
         if (normalizedScript.Equals("arab", StringComparison.Ordinal)
            || normalizedScript.Equals("hebr", StringComparison.Ordinal)
            || normalizedScript.Equals("syrc", StringComparison.Ordinal)
            || normalizedScript.Equals("thaa", StringComparison.Ordinal)
            || normalizedScript.Equals("nkoo", StringComparison.Ordinal)
            || normalizedScript.Equals("adlm", StringComparison.Ordinal)
            || normalizedScript.Equals("mand", StringComparison.Ordinal))
         {
            return TextDirection.RightToLeft;
         }

         return TextDirection.LeftToRight;
      }

      if (fullNormalized.Equals("qps-plocm", StringComparison.Ordinal)
         || fullNormalized.Equals("ar-xb", StringComparison.Ordinal))
      {
         return TextDirection.RightToLeft;
      }

      if (normalizedLanguage.Equals("ar", StringComparison.Ordinal)
         || normalizedLanguage.Equals("he", StringComparison.Ordinal)
         || normalizedLanguage.Equals("iw", StringComparison.Ordinal)
         || normalizedLanguage.Equals("fa", StringComparison.Ordinal)
         || normalizedLanguage.Equals("ur", StringComparison.Ordinal)
         || normalizedLanguage.Equals("ps", StringComparison.Ordinal)
         || normalizedLanguage.Equals("sd", StringComparison.Ordinal)
         || normalizedLanguage.Equals("yi", StringComparison.Ordinal)
         || normalizedLanguage.Equals("dv", StringComparison.Ordinal)
         || normalizedLanguage.Equals("ug", StringComparison.Ordinal)
         || normalizedLanguage.Equals("ckb", StringComparison.Ordinal)
         || normalizedLanguage.Equals("ku", StringComparison.Ordinal)
         || normalizedLanguage.Equals("syr", StringComparison.Ordinal)
         || normalizedLanguage.Equals("nqo", StringComparison.Ordinal))
      {
         return TextDirection.RightToLeft;
      }

      return TextDirection.LeftToRight;
   }

   /// <inheritdoc />
   public bool Equals(LocaleTag other)
      => string.Equals(Normalized, other.Normalized, StringComparison.Ordinal);

   /// <inheritdoc />
   public override bool Equals([NotNullWhen(true)] object? obj)
      => obj is LocaleTag other && Equals(other);

   /// <inheritdoc />
   public override int GetHashCode()
      => StringComparer.Ordinal.GetHashCode(Normalized);

   /// <inheritdoc />
   public int CompareTo(LocaleTag other)
      => string.CompareOrdinal(Normalized, other.Normalized);

   /// <inheritdoc />
   public override string ToString()
      => Canonical;

   /// <inheritdoc />
   public string ToString(string? format, IFormatProvider? formatProvider)
      => string.Equals(format, "l", StringComparison.Ordinal) || string.Equals(format, "lower", StringComparison.OrdinalIgnoreCase)
         ? Normalized
         : Canonical;

   /// <inheritdoc />
   public bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
   {
      var text = format.Equals("l", StringComparison.Ordinal) || format.Equals("lower", StringComparison.OrdinalIgnoreCase)
         ? Normalized
         : Canonical;

      if (destination.Length < text.Length)
      {
         charsWritten = 0;
         return false;
      }

      text.AsSpan().CopyTo(destination);
      charsWritten = text.Length;
      return true;
   }

   /// <inheritdoc />
   public bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format, IFormatProvider? provider)
   {
      var text = format.Equals("l", StringComparison.Ordinal) || format.Equals("lower", StringComparison.OrdinalIgnoreCase)
         ? Normalized
         : Canonical;

      if (utf8Destination.Length < text.Length)
      {
         bytesWritten = 0;
         return false;
      }

      bytesWritten = Encoding.ASCII.GetBytes(text.AsSpan(), utf8Destination);
      return true;
   }

   /// <summary>Checks equality between two <see cref="LocaleTag"/> values.</summary>
   public static bool operator ==(LocaleTag left, LocaleTag right)
      => left.Equals(right);

   /// <summary>Checks inequality between two <see cref="LocaleTag"/> values.</summary>
   public static bool operator !=(LocaleTag left, LocaleTag right)
      => !left.Equals(right);

   private static bool HasValidParentSlice(ReadOnlySpan<char> canonical)
   {
      var dash = canonical.LastIndexOf('-');

      if (dash <= 0)
      {
         return false;
      }

      var slice = canonical[..dash];

      while (slice.Length > 2 && slice[^2] == '-')
      {
         slice = slice[..^2];
      }

      return slice.Length >= 2;
   }

   private static bool IsValidAsciiSubtag(ReadOnlySpan<char> subtag)
   {
      for (var i = 0; i < subtag.Length; i++)
      {
         var ch = subtag[i];

         if (ch is (< 'a' or > 'z') and (< 'A' or > 'Z') and (< '0' or > '9'))
         {
            return false;
         }
      }

      return true;
   }

   private static bool IsAllAsciiLetters(ReadOnlySpan<char> span)
   {
      for (var i = 0; i < span.Length; i++)
      {
         var ch = span[i];

         if (!((ch is >= 'a' and <= 'z') || (ch is >= 'A' and <= 'Z')))
         {
            return false;
         }
      }

      return true;
   }

   private static bool IsAllAsciiDigits(ReadOnlySpan<char> span)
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

   private static void WriteLower(ReadOnlySpan<char> source, Span<char> destination)
   {
      for (var i = 0; i < source.Length; i++)
      {
         destination[i] = char.ToLowerInvariant(source[i]);
      }
   }

   private static void WriteUpper(ReadOnlySpan<char> source, Span<char> destination)
   {
      for (var i = 0; i < source.Length; i++)
      {
         destination[i] = char.ToUpperInvariant(source[i]);
      }
   }
}
