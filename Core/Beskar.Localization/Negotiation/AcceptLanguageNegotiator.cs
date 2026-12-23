using Beskar.Localization.Contracts.Models;

namespace Beskar.Localization.Negotiation;

/// <summary>
/// Zero-allocation RFC 9110 <c>Accept-Language</c> span parser and BCP-47 locale negotiator supporting
/// char and UTF-8 byte spans, fixed-point quality weights, specificity-aware <c>q=0</c> exclusions,
/// wildcards, likely-subtag equivalence, and custom fallback chains.
/// </summary>
public static class AcceptLanguageNegotiator
{
   /// <summary>Maximum inspected header length in characters or bytes to bound untrusted input processing.</summary>
   public const int MaxHeaderLength = 2048;

   /// <summary>Maximum number of comma-separated ranges evaluated in a single <c>Accept-Language</c> header.</summary>
   public const int MaxRanges = 64;

   private const int MaxSubtagSteps = 8;
   private const int MaxFallbackHops = 8;

   private const byte SpecificityNone = 0;
   private const byte SpecificityWildcard = 1;
   private const byte SpecificityPrefixExtension = 2;
   private const byte SpecificityParentFallback = 3;
   private const byte SpecificityCustomFallback = 4;
   private const byte SpecificityAlias = 5;
   private const byte SpecificityExact = 6;

   /// <summary>Negotiates the highest-preference supported locale from an <c>Accept-Language</c> character span, returning <paramref name="defaultLocale"/> when none match.</summary>
   public static LocaleTag Negotiate(
      ReadOnlySpan<char> headerValue,
      ReadOnlySpan<LocaleTag> supportedLocales,
      LocaleTag defaultLocale,
      ReadOnlySpan<KeyValuePair<string, string>> aliases = default,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks = default)
      => TryNegotiate(headerValue, supportedLocales, out var matched, aliases, customFallbacks)
         ? matched
         : defaultLocale;

   /// <summary>Negotiates the highest-preference supported locale from an <c>Accept-Language</c> UTF-8 byte span, returning <paramref name="defaultLocale"/> when none match.</summary>
   public static LocaleTag NegotiateUtf8(
      ReadOnlySpan<byte> headerValueUtf8,
      ReadOnlySpan<LocaleTag> supportedLocales,
      LocaleTag defaultLocale,
      ReadOnlySpan<KeyValuePair<string, string>> aliases = default,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks = default)
      => TryNegotiateUtf8(headerValueUtf8, supportedLocales, out var matched, aliases, customFallbacks)
         ? matched
         : defaultLocale;

   /// <summary>Attempts to negotiate a supported locale from an <c>Accept-Language</c> UTF-8 byte span without heap allocation.</summary>
   public static bool TryNegotiateUtf8(
      ReadOnlySpan<byte> headerValueUtf8,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out LocaleTag matched,
      ReadOnlySpan<KeyValuePair<string, string>> aliases = default,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks = default)
   {
      if (headerValueUtf8.IsEmpty || supportedLocales.IsEmpty)
      {
         matched = default;
         return false;
      }

      for (var i = 0; i < headerValueUtf8.Length; i++)
      {
         var b = headerValueUtf8[i];

         if (b is (byte)'\r' or (byte)'\n' or 0 or > 0x7E || (b < (byte)' ' && b != (byte)'\t'))
         {
            matched = default;
            return false;
         }
      }

      var len = Math.Min(headerValueUtf8.Length, MaxHeaderLength);
      Span<char> charBuffer = stackalloc char[len];

      for (var i = 0; i < len; i++)
      {
         charBuffer[i] = (char)headerValueUtf8[i];
      }

      return TryNegotiate(charBuffer, supportedLocales, out matched, aliases, customFallbacks);
   }

   /// <summary>Attempts to negotiate a supported locale from an <c>Accept-Language</c> character span without heap allocation.</summary>
   public static bool TryNegotiate(
      ReadOnlySpan<char> headerValue,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out LocaleTag matched,
      ReadOnlySpan<KeyValuePair<string, string>> aliases = default,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks = default)
   {
      if (headerValue.IsEmpty || supportedLocales.IsEmpty)
      {
         matched = default;
         return false;
      }

      if (ContainsForbiddenControlChars(headerValue))
      {
         matched = default;
         return false;
      }

      if (headerValue.Length > MaxHeaderLength)
      {
         headerValue = headerValue[..MaxHeaderLength];
      }

      if (headerValue.IndexOfAny(',', ';') < 0)
      {
         var trimmedSingle = headerValue.Trim();

         if (trimmedSingle.Equals("*", StringComparison.Ordinal))
         {
            matched = supportedLocales[0];
            return true;
         }

         if (TryResolveLocaleIndex(trimmedSingle, supportedLocales, out var singleIndex, out _, aliases, customFallbacks))
         {
            matched = supportedLocales[singleIndex];
            return true;
         }

         matched = default;
         return false;
      }

      var count = supportedLocales.Length;
      var bestQuality = count <= 64 ? stackalloc short[count] : new short[count];
      var bestSpecificity = count <= 64 ? stackalloc byte[count] : new byte[count];
      var bestOrder = count <= 64 ? stackalloc int[count] : new int[count];
      var excludedSpecificity = count <= 64 ? stackalloc byte[count] : new byte[count];

      bestQuality.Fill(-1);
      bestSpecificity.Clear();
      bestOrder.Fill(int.MaxValue);
      excludedSpecificity.Clear();

      var remaining = headerValue;
      var rangeIndex = 0;
      Span<char> normBuf = stackalloc char[LocaleTag.MaxLength];

      while (!remaining.IsEmpty && rangeIndex < MaxRanges)
      {
         var comma = remaining.IndexOf(',');
         ReadOnlySpan<char> item;

         if (comma >= 0)
         {
            item = remaining[..comma];
            remaining = remaining[(comma + 1)..];
         }
         else
         {
            item = remaining;
            remaining = [];
         }

         item = item.Trim();

         if (item.IsEmpty)
         {
            continue;
         }

         rangeIndex++;

         ushort qualityMilli = 1000;
         var tag = item;
         var semi = item.IndexOf(';');

         if (semi >= 0)
         {
            tag = item[..semi].Trim();
            var parameters = item[(semi + 1)..];

            if (!TryParseQualityMilli(parameters, out qualityMilli))
            {
               continue;
            }
         }

         if (tag.IsEmpty)
         {
            continue;
         }

         if (tag.Equals("*", StringComparison.Ordinal))
         {
            if (qualityMilli == 0)
            {
               for (var i = 0; i < count; i++)
               {
                  if (excludedSpecificity[i] < SpecificityWildcard)
                  {
                     excludedSpecificity[i] = SpecificityWildcard;
                  }
               }
            }
            else
            {
               for (var i = 0; i < count; i++)
               {
                  UpdateCandidate(
                     i,
                     (short)qualityMilli,
                     SpecificityWildcard,
                     rangeIndex,
                     bestQuality,
                     bestSpecificity,
                     bestOrder);
               }
            }

            continue;
         }

         if (tag.Length > LocaleTag.MaxLength || !LocaleTagNormalizer.TryNormalize(tag, normBuf, out var normLen))
         {
            continue;
         }

         ReadOnlySpan<char> normalized = normBuf[..normLen];

         if (qualityMilli == 0)
         {
            MarkExcluded(normalized, supportedLocales, excludedSpecificity, aliases);
            continue;
         }

         if (TryResolveNormalizedIndex(normalized, supportedLocales, out var idx, out var specificity, aliases, customFallbacks))
         {
            if (specificity == SpecificityPrefixExtension)
            {
               UpdatePrefixExtensionCandidates(
                  normalized,
                  supportedLocales,
                  (short)qualityMilli,
                  rangeIndex,
                  bestQuality,
                  bestSpecificity,
                  bestOrder);
            }
            else
            {
               UpdateCandidate(
                  idx,
                  (short)qualityMilli,
                  specificity,
                  rangeIndex,
                  bestQuality,
                  bestSpecificity,
                  bestOrder);
            }
         }
      }

      var winnerIndex = -1;
      short winnerQuality = 0;
      byte winnerSpecificity = 0;
      var winnerOrder = int.MaxValue;

      for (var i = 0; i < count; i++)
      {
         var q = bestQuality[i];
         var spec = bestSpecificity[i];

         if (q <= 0 || excludedSpecificity[i] >= spec)
         {
            continue;
         }

         if (q > winnerQuality
            || (q == winnerQuality && spec > winnerSpecificity)
            || (q == winnerQuality && spec == winnerSpecificity && bestOrder[i] < winnerOrder))
         {
            winnerQuality = q;
            winnerSpecificity = spec;
            winnerOrder = bestOrder[i];
            winnerIndex = i;
         }
      }

      if (winnerIndex >= 0)
      {
         matched = supportedLocales[winnerIndex];
         return true;
      }

      matched = default;
      return false;
   }

   /// <summary>Resolves a single requested locale span against <paramref name="supportedLocales"/> using aliases, custom fallbacks, likely subtags, and BCP-47 parent tags.</summary>
   public static bool TryResolveLocale(
      ReadOnlySpan<char> requestedLocale,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out LocaleTag resolved,
      ReadOnlySpan<KeyValuePair<string, string>> aliases = default,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks = default)
   {
      if (TryResolveLocaleIndex(requestedLocale, supportedLocales, out var index, out _, aliases, customFallbacks))
      {
         resolved = supportedLocales[index];
         return true;
      }

      resolved = default;
      return false;
   }

   /// <summary>Parses an <c>Accept-Language</c> header into normalized ranges sorted by descending quality weight and ascending original order.</summary>
   public static IReadOnlyList<AcceptedLanguageRange> ParseRanges(ReadOnlySpan<char> headerValue)
   {
      if (headerValue.IsEmpty || ContainsForbiddenControlChars(headerValue))
      {
         return [];
      }

      if (headerValue.Length > MaxHeaderLength)
      {
         headerValue = headerValue[..MaxHeaderLength];
      }

      var results = new List<AcceptedLanguageRange>();
      var remaining = headerValue;
      var index = 0;

      while (!remaining.IsEmpty && results.Count < MaxRanges)
      {
         var comma = remaining.IndexOf(',');
         ReadOnlySpan<char> item;

         if (comma >= 0)
         {
            item = remaining[..comma];
            remaining = remaining[(comma + 1)..];
         }
         else
         {
            item = remaining;
            remaining = [];
         }

         item = item.Trim();

         if (item.IsEmpty)
         {
            continue;
         }

         ushort qualityMilli = 1000;
         var tag = item;
         var semi = item.IndexOf(';');

         if (semi >= 0)
         {
            tag = item[..semi].Trim();

            if (!TryParseQualityMilli(item[(semi + 1)..], out qualityMilli))
            {
               index++;
               continue;
            }
         }

         if (tag.IsEmpty)
         {
            index++;
            continue;
         }

         if (tag.Equals("*", StringComparison.Ordinal))
         {
            results.Add(new AcceptedLanguageRange("*", qualityMilli, index, true));
         }
         else if (LocaleTag.TryParse(tag, out var parsedTag))
         {
            results.Add(new AcceptedLanguageRange(parsedTag.Canonical, qualityMilli, index, false));
         }

         index++;
      }

      results.Sort(static (left, right) =>
      {
         var qCmp = right.QualityMilli.CompareTo(left.QualityMilli);
         return qCmp != 0 ? qCmp : left.OriginalIndex.CompareTo(right.OriginalIndex);
      });

      return results;
   }

   internal static bool TryParseQualityMilli(ReadOnlySpan<char> parameters, out ushort qualityMilli)
   {
      qualityMilli = 1000;
      var seenQ = false;
      var remaining = parameters;

      while (!remaining.IsEmpty)
      {
         var semi = remaining.IndexOf(';');
         ReadOnlySpan<char> segment;

         if (semi >= 0)
         {
            segment = remaining[..semi].Trim();
            remaining = remaining[(semi + 1)..];
         }
         else
         {
            segment = remaining.Trim();
            remaining = [];
         }

         if (segment.IsEmpty)
         {
            continue;
         }

         var eq = segment.IndexOf('=');

         if (eq < 0)
         {
            if (segment.Equals("q", StringComparison.OrdinalIgnoreCase))
            {
               return false;
            }

            continue;
         }

         var key = segment[..eq].Trim();

         if (!key.Equals("q", StringComparison.OrdinalIgnoreCase))
         {
            continue;
         }

         if (seenQ)
         {
            return false;
         }

         seenQ = true;
         var value = segment[(eq + 1)..].Trim();

         if (!TryParseExactQValue(value, out qualityMilli))
         {
            return false;
         }
      }

      return true;
   }

   private static bool TryParseExactQValue(ReadOnlySpan<char> value, out ushort milli)
   {
      milli = 0;

      if (value.IsEmpty || value.Length > 5)
      {
         return false;
      }

      if (value[0] == '1')
      {
         if (value.Length == 1)
         {
            milli = 1000;
            return true;
         }

         if (value.Length < 3 || value[1] != '.')
         {
            return false;
         }

         for (var i = 2; i < value.Length; i++)
         {
            if (value[i] != '0')
            {
               return false;
            }
         }

         milli = 1000;
         return true;
      }

      if (value[0] == '0')
      {
         if (value.Length == 1)
         {
            milli = 0;
            return true;
         }

         if (value.Length < 3 || value[1] != '.')
         {
            return false;
         }

         var fracDigits = value.Length - 2;

         if (fracDigits > 3)
         {
            return false;
         }

         var result = 0;
         var multiplier = 100;

         for (var i = 2; i < value.Length; i++)
         {
            var ch = value[i];

            if (ch is < '0' or > '9')
            {
               return false;
            }

            result += (ch - '0') * multiplier;
            multiplier /= 10;
         }

         milli = (ushort)result;
         return true;
      }

      return false;
   }

   private static void UpdatePrefixExtensionCandidates(
      ReadOnlySpan<char> normalizedTag,
      ReadOnlySpan<LocaleTag> supportedLocales,
      short qualityMilli,
      int order,
      Span<short> bestQuality,
      Span<byte> bestSpecificity,
      Span<int> bestOrder)
   {
      var current = normalizedTag;
      var steps = 0;

      while (!current.IsEmpty && steps++ < MaxSubtagSteps)
      {
         var matchedAny = false;

         for (var i = 0; i < supportedLocales.Length; i++)
         {
            var sup = supportedLocales[i].Normalized.AsSpan();

            if (sup.Length > current.Length
               && sup[current.Length] == '-'
               && sup[..current.Length].Equals(current, StringComparison.Ordinal))
            {
               UpdateCandidate(i, qualityMilli, SpecificityPrefixExtension, order, bestQuality, bestSpecificity, bestOrder);
               matchedAny = true;
            }
         }

         if (matchedAny)
         {
            return;
         }

         current = LocaleTagNormalizer.GetParent(current);
      }
   }

   private static void UpdateCandidate(
      int index,
      short qualityMilli,
      byte specificity,
      int order,
      Span<short> bestQuality,
      Span<byte> bestSpecificity,
      Span<int> bestOrder)
   {
      if (specificity > bestSpecificity[index]
         || (specificity == bestSpecificity[index] && qualityMilli > bestQuality[index]))
      {
         bestQuality[index] = qualityMilli;
         bestSpecificity[index] = specificity;
         bestOrder[index] = order;
      }
   }

   private static void MarkExcluded(
      ReadOnlySpan<char> normalizedTag,
      ReadOnlySpan<LocaleTag> supportedLocales,
      Span<byte> excludedSpecificity,
      ReadOnlySpan<KeyValuePair<string, string>> aliases)
   {
      for (var i = 0; i < supportedLocales.Length; i++)
      {
         var sup = supportedLocales[i].Normalized.AsSpan();

         if (sup.Equals(normalizedTag, StringComparison.Ordinal))
         {
            excludedSpecificity[i] = SpecificityExact;
            continue;
         }

         if (sup.Length > normalizedTag.Length
            && sup[normalizedTag.Length] == '-'
            && sup[..normalizedTag.Length].Equals(normalizedTag, StringComparison.Ordinal))
         {
            if (excludedSpecificity[i] < SpecificityParentFallback)
            {
               excludedSpecificity[i] = SpecificityParentFallback;
            }
         }
      }

      if (TryLookupPair(aliases, normalizedTag, out var aliased)
         && TryFindExact(aliased.AsSpan(), supportedLocales, out var aliasIdx))
      {
         if (excludedSpecificity[aliasIdx] < SpecificityAlias)
         {
            excludedSpecificity[aliasIdx] = SpecificityAlias;
         }
      }
   }

   private static bool TryResolveLocaleIndex(
      ReadOnlySpan<char> requestedLocale,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out int index,
      out byte specificity,
      ReadOnlySpan<KeyValuePair<string, string>> aliases,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks)
   {
      if (requestedLocale.IsEmpty || requestedLocale.Length > LocaleTag.MaxLength)
      {
         index = -1;
         specificity = SpecificityNone;
         return false;
      }

      Span<char> normBuf = stackalloc char[LocaleTag.MaxLength];

      if (!LocaleTagNormalizer.TryNormalize(requestedLocale, normBuf, out var normLen))
      {
         index = -1;
         specificity = SpecificityNone;
         return false;
      }

      return TryResolveNormalizedIndex(normBuf[..normLen], supportedLocales, out index, out specificity, aliases, customFallbacks);
   }

   private static bool TryResolveNormalizedIndex(
      ReadOnlySpan<char> normalizedTag,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out int index,
      out byte specificity,
      ReadOnlySpan<KeyValuePair<string, string>> aliases,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks)
   {
      if (TryFindExact(normalizedTag, supportedLocales, out index))
      {
         specificity = SpecificityExact;
         return true;
      }

      if (TryLookupPair(aliases, normalizedTag, out var explicitAlias))
      {
         var aliasSpan = explicitAlias.AsSpan();

         if (TryFindExact(aliasSpan, supportedLocales, out index))
         {
            specificity = SpecificityAlias;
            return true;
         }

         if (TryResolveFallbackChain(aliasSpan, supportedLocales, out index, out specificity, aliases, customFallbacks))
         {
            return true;
         }

         if (TryResolveParentChain(aliasSpan, supportedLocales, out index, out specificity, aliases, customFallbacks))
         {
            return true;
         }
      }

      var likelyAlias = LocaleTagNormalizer.GetLikelySubtagAlias(normalizedTag);

      if (!likelyAlias.IsEmpty && TryFindExact(likelyAlias, supportedLocales, out index))
      {
         specificity = SpecificityAlias;
         return true;
      }

      if (TryResolveFallbackChain(normalizedTag, supportedLocales, out index, out specificity, aliases, customFallbacks))
      {
         return true;
      }

      if (TryResolveParentChain(normalizedTag, supportedLocales, out index, out specificity, aliases, customFallbacks))
      {
         return true;
      }

      var current = normalizedTag;
      var steps = 0;

      while (!current.IsEmpty && steps++ < MaxSubtagSteps)
      {
         for (var i = 0; i < supportedLocales.Length; i++)
         {
            var sup = supportedLocales[i].Normalized.AsSpan();

            if (sup.Length > current.Length
               && sup[current.Length] == '-'
               && sup[..current.Length].Equals(current, StringComparison.Ordinal))
            {
               index = i;
               specificity = SpecificityPrefixExtension;
               return true;
            }
         }

         current = LocaleTagNormalizer.GetParent(current);
      }

      index = -1;
      specificity = SpecificityNone;
      return false;
   }

   private static bool TryResolveFallbackChain(
      ReadOnlySpan<char> startTag,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out int index,
      out byte specificity,
      ReadOnlySpan<KeyValuePair<string, string>> aliases,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks)
   {
      var fallbackCursor = startTag;

      for (var hop = 0; hop < MaxFallbackHops; hop++)
      {
         if (!TryLookupPair(customFallbacks, fallbackCursor, out var nextFallback)
            && !TryLookupPair(aliases, fallbackCursor, out nextFallback))
         {
            break;
         }

         var nextSpan = nextFallback.AsSpan();

         if (TryFindExact(nextSpan, supportedLocales, out index))
         {
            specificity = SpecificityCustomFallback;
            return true;
         }

         fallbackCursor = nextSpan;
      }

      index = -1;
      specificity = SpecificityNone;
      return false;
   }

   private static bool TryResolveParentChain(
      ReadOnlySpan<char> startTag,
      ReadOnlySpan<LocaleTag> supportedLocales,
      out int index,
      out byte specificity,
      ReadOnlySpan<KeyValuePair<string, string>> aliases,
      ReadOnlySpan<KeyValuePair<string, string>> customFallbacks)
   {
      var current = LocaleTagNormalizer.GetParent(startTag);
      var steps = 0;

      while (!current.IsEmpty && steps++ < MaxSubtagSteps)
      {
         if (TryFindExact(current, supportedLocales, out index))
         {
            specificity = SpecificityParentFallback;
            return true;
         }

         if (TryLookupPair(aliases, current, out var parentAlias)
            && TryFindExact(parentAlias.AsSpan(), supportedLocales, out index))
         {
            specificity = SpecificityParentFallback;
            return true;
         }

         var parentLikely = LocaleTagNormalizer.GetLikelySubtagAlias(current);

         if (!parentLikely.IsEmpty && TryFindExact(parentLikely, supportedLocales, out index))
         {
            specificity = SpecificityParentFallback;
            return true;
         }

         if (TryLookupPair(customFallbacks, current, out var parentCustom)
            && TryFindExact(parentCustom.AsSpan(), supportedLocales, out index))
         {
            specificity = SpecificityCustomFallback;
            return true;
         }

         current = LocaleTagNormalizer.GetParent(current);
      }

      index = -1;
      specificity = SpecificityNone;
      return false;
   }

   private static bool TryFindExact(ReadOnlySpan<char> normalizedCandidate, ReadOnlySpan<LocaleTag> supportedLocales, out int index)
   {
      for (var i = 0; i < supportedLocales.Length; i++)
      {
         if (supportedLocales[i].Normalized.AsSpan().Equals(normalizedCandidate, StringComparison.Ordinal))
         {
            index = i;
            return true;
         }
      }

      index = -1;
      return false;
   }

   private static bool TryLookupPair(
      ReadOnlySpan<KeyValuePair<string, string>> pairs,
      ReadOnlySpan<char> normalizedKey,
      out string value)
   {
      for (var i = 0; i < pairs.Length; i++)
      {
         if (pairs[i].Key.AsSpan().Equals(normalizedKey, StringComparison.OrdinalIgnoreCase))
         {
            value = pairs[i].Value;
            return true;
         }
      }

      value = string.Empty;
      return false;
   }

   private static bool ContainsForbiddenControlChars(ReadOnlySpan<char> span)
   {
      for (var i = 0; i < span.Length; i++)
      {
         var ch = span[i];

         if (ch is '\r' or '\n' or '\0' || (ch < ' ' && ch != '\t'))
         {
            return true;
         }
      }

      return false;
   }
}
