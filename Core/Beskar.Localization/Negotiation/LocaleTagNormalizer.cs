namespace Beskar.Localization.Negotiation;

/// <summary>
/// Zero-allocation BCP-47 tag normalization, subtag slicing, and likely-subtag equivalence helpers.
/// </summary>
public static class LocaleTagNormalizer
{
   /// <summary>Normalizes a BCP-47 tag span to lowercase hyphenated form inside <paramref name="destination"/> without allocating.</summary>
   public static bool TryNormalize(ReadOnlySpan<char> tag, Span<char> destination, out int charsWritten)
   {
      var start = 0;
      var end = tag.Length;

      while (start < end && (tag[start] == ' ' || tag[start] == '\t'))
      {
         start++;
      }

      while (end > start && (tag[end - 1] == ' ' || tag[end - 1] == '\t'))
      {
         end--;
      }

      var trimmed = tag[start..end];

      if (trimmed.IsEmpty || trimmed.Length > destination.Length)
      {
         charsWritten = 0;
         return false;
      }

      for (var i = 0; i < trimmed.Length; i++)
      {
         var ch = trimmed[i];

         if (ch is '\r' or '\n' or '\0' || ch < ' ' || ch > 0x7E)
         {
            charsWritten = 0;
            return false;
         }

         destination[i] = ch == '_' ? '-' : char.ToLowerInvariant(ch);
      }

      charsWritten = trimmed.Length;
      return true;
   }

   /// <summary>Normalizes an ASCII/UTF-8 BCP-47 tag byte span directly into lowercase <paramref name="destination"/> characters without allocating.</summary>
   public static bool TryNormalizeUtf8(ReadOnlySpan<byte> tagUtf8, Span<char> destination, out int charsWritten)
   {
      var start = 0;
      var end = tagUtf8.Length;

      while (start < end && (tagUtf8[start] == (byte)' ' || tagUtf8[start] == (byte)'\t'))
      {
         start++;
      }

      while (end > start && (tagUtf8[end - 1] == (byte)' ' || tagUtf8[end - 1] == (byte)'\t'))
      {
         end--;
      }

      var len = end - start;

      if (len <= 0 || len > destination.Length)
      {
         charsWritten = 0;
         return false;
      }

      for (var i = 0; i < len; i++)
      {
         var b = tagUtf8[start + i];

         if (b < 0x20 || b > 0x7E)
         {
            charsWritten = 0;
            return false;
         }

         var ch = (char)b;
         destination[i] = ch == '_' ? '-' : char.ToLowerInvariant(ch);
      }

      charsWritten = len;
      return true;
   }

   /// <summary>Returns the parent slice of a normalized BCP-47 tag (for example, <c>"zh-hant-hk"</c> to <c>"zh-hant"</c>, or <c>"en-u-ca"</c> to <c>"en"</c>), or empty when no parent exists.</summary>
   public static ReadOnlySpan<char> GetParent(ReadOnlySpan<char> normalizedTag)
   {
      if (normalizedTag.IsEmpty)
      {
         return [];
      }

      var slice = normalizedTag;
      var dash = slice.LastIndexOf('-');

      if (dash <= 0)
      {
         return [];
      }

      slice = slice[..dash];

      while (slice.Length > 2 && slice[^2] == '-')
      {
         slice = slice[..^2];
      }

      return slice.Length > 1 ? slice : [];
   }

   /// <summary>Extracts the primary language subtag (before the first <c>'-'</c> or <c>'_'</c>).</summary>
   public static ReadOnlySpan<char> GetPrimaryLanguage(ReadOnlySpan<char> tag)
   {
      var trimmed = tag.Trim();

      if (trimmed.IsEmpty)
      {
         return [];
      }

      var sep = trimmed.IndexOfAny('-', '_');
      return sep >= 0 ? trimmed[..sep] : trimmed;
   }

   /// <summary>Maps common CLDR likely-subtag and legacy language aliases (for example, <c>zh-cn</c> to <c>zh-hans</c>, <c>zh-tw</c> to <c>zh-hant</c>, <c>iw</c> to <c>he</c>).</summary>
   public static ReadOnlySpan<char> GetLikelySubtagAlias(ReadOnlySpan<char> normalizedTag)
      => normalizedTag switch
      {
         "zh-cn" or "zh-sg" => "zh-hans",
         "zh-tw" or "zh-hk" or "zh-mo" => "zh-hant",
         "zh-hans-cn" => "zh-cn",
         "zh-hant-tw" => "zh-tw",
         "iw" => "he",
         "in" => "id",
         "no" => "nb",
         "nb" => "no",
         "tl" => "fil",
         "fil" => "tl",
         "sr-rs" => "sr-cyrl",
         "sr-me" => "sr-latn",
         _ => []
      };
}
