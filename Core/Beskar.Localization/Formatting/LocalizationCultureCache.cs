using System.Collections.Concurrent;
using System.Globalization;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Formatting;

/// <summary>
/// Bounded, thread-safe read-only <see cref="CultureInfo"/> cache resolving neutral cultures to specific cultures
/// for accurate currency and number formatting while guarding against unbounded allocations from untrusted locale inputs.
/// </summary>
public static class LocalizationCultureCache
{
   private const int MaxCacheEntries = 512;

   private static readonly ConcurrentDictionary<string, CultureInfo> Cache = new(StringComparer.Ordinal);
   private static int _count;

   /// <summary>Returns a cached read-only <see cref="CultureInfo"/> for <paramref name="locale"/>, falling back cleanly to <see cref="CultureInfo.InvariantCulture"/>.</summary>
   public static CultureInfo Get(ReadOnlySpan<char> locale)
   {
      if (locale.IsEmpty)
      {
         return CultureInfo.InvariantCulture;
      }

      Span<char> normBuf = stackalloc char[64];

      if (locale.Length > normBuf.Length || !LocaleTagNormalizer.TryNormalize(locale, normBuf, out var len))
      {
         return CultureInfo.InvariantCulture;
      }

      var normalizedSpan = normBuf[..len];

      if (normalizedSpan is "qps-ploc" or "qps-plocm" or "en-xa" or "ar-xb")
      {
         return CultureInfo.InvariantCulture;
      }

      var lookup = Cache.GetAlternateLookup<ReadOnlySpan<char>>();

      if (lookup.TryGetValue(normalizedSpan, out var cached))
      {
         return cached;
      }

      var key = new string(normalizedSpan);
      var culture = ResolveCulture(key);

      if (Volatile.Read(ref _count) < MaxCacheEntries && Cache.TryAdd(key, culture))
      {
         Interlocked.Increment(ref _count);
      }

      return culture;
   }

   private static CultureInfo ResolveCulture(string normalizedLocale)
   {
      var current = normalizedLocale.AsSpan();

      while (!current.IsEmpty)
      {
         try
         {
            var culture = CultureInfo.GetCultureInfo(current.ToString());

            if (culture.IsNeutralCulture)
            {
               try
               {
                  culture = CultureInfo.CreateSpecificCulture(culture.Name);
               }
               catch (CultureNotFoundException)
               {
                  // ignored
               }
            }

            return CultureInfo.ReadOnly(culture);
         }
         catch (CultureNotFoundException)
         {
            // ignored
         }

         current = LocaleTagNormalizer.GetParent(current);
      }

      return CultureInfo.InvariantCulture;
   }
}
