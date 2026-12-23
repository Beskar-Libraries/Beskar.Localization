using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Runtime;

/// <summary>
/// Bounded, thread-safe in-memory <see cref="ILocalizationOverrideProvider"/> supporting global and per-tenant
/// runtime message template overrides with BCP-47 parent fallback and fail-closed capacity enforcement.
/// </summary>
public sealed class InMemoryLocalizationOverrideProvider : ILocalizationOverrideProvider
{
   private readonly ConcurrentDictionary<string, string> _overrides = new(StringComparer.Ordinal);
   private readonly object _capacityLock = new();
   private readonly int _maxEntries;

   /// <summary>Gets the current number of registered runtime template overrides.</summary>
   public int Count => _overrides.Count;

   /// <summary>Gets the maximum permitted number of stored runtime template overrides.</summary>
   public int MaxEntries => _maxEntries;

   /// <summary>Initializes a bounded override provider with <paramref name="maxEntries"/> capacity.</summary>
   public InMemoryLocalizationOverrideProvider(int maxEntries = 10_000)
   {
      if (maxEntries <= 0)
      {
         throw new ArgumentOutOfRangeException(nameof(maxEntries), "Maximum override entries must be positive.");
      }

      _maxEntries = maxEntries;
   }

   /// <summary>Attempts to register or update a runtime template override, returning <see langword="false"/> if adding a new entry would exceed <see cref="MaxEntries"/>.</summary>
   public bool TrySetOverride(string locale, string key, string template, string? scopeId = null)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(locale);
      ArgumentException.ThrowIfNullOrWhiteSpace(key);
      ArgumentNullException.ThrowIfNull(template);

      var normalizedLocale = LocaleTag.TryParse(locale, out var tag) ? tag.Normalized : locale.Trim().ToLowerInvariant();
      var compositeKey = BuildCompositeKey(scopeId.AsSpan(), normalizedLocale.AsSpan(), key.AsSpan());

      lock (_capacityLock)
      {
         if (!_overrides.ContainsKey(compositeKey) && _overrides.Count >= _maxEntries)
         {
            return false;
         }

         _overrides[compositeKey] = template;
         return true;
      }
   }

   /// <summary>Removes an existing runtime template override.</summary>
   public bool RemoveOverride(string locale, string key, string? scopeId = null)
   {
      if (string.IsNullOrWhiteSpace(locale) || string.IsNullOrWhiteSpace(key))
      {
         return false;
      }

      var normalizedLocale = LocaleTag.TryParse(locale, out var tag) ? tag.Normalized : locale.Trim().ToLowerInvariant();
      var compositeKey = BuildCompositeKey(scopeId.AsSpan(), normalizedLocale.AsSpan(), key.AsSpan());

      lock (_capacityLock)
      {
         return _overrides.TryRemove(compositeKey, out _);
      }
   }

   /// <summary>Clears all stored overrides.</summary>
   public void Clear()
   {
      lock (_capacityLock)
      {
         _overrides.Clear();
      }
   }

   /// <inheritdoc />
   public bool TryGetOverride(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<char> scopeId,
      [NotNullWhen(true)] out string? template)
   {
      if (key.IsEmpty || _overrides.IsEmpty)
      {
         template = null;
         return false;
      }

      Span<char> normBuf = stackalloc char[LocaleTag.MaxLength];

      if (locale.Length > normBuf.Length || !LocaleTagNormalizer.TryNormalize(locale, normBuf, out var normLen))
      {
         template = null;
         return false;
      }

      var normalizedLocale = normBuf[..normLen];

      if (!scopeId.IsEmpty && TryLookupWithParentFallback(scopeId, normalizedLocale, key, out template))
      {
         return true;
      }

      return TryLookupWithParentFallback([], normalizedLocale, key, out template);
   }

   private bool TryLookupWithParentFallback(
      ReadOnlySpan<char> scopeId,
      ReadOnlySpan<char> normalizedLocale,
      ReadOnlySpan<char> key,
      [NotNullWhen(true)] out string? template)
   {
      var lookup = _overrides.GetAlternateLookup<ReadOnlySpan<char>>();
      var currentLocale = normalizedLocale;
      Span<char> keyBuf = stackalloc char[256];

      while (!currentLocale.IsEmpty)
      {
         var totalLen = scopeId.Length + currentLocale.Length + key.Length + 2;

         if (totalLen <= keyBuf.Length)
         {
            WriteCompositeKey(scopeId, currentLocale, key, keyBuf);

            if (lookup.TryGetValue(keyBuf[..totalLen], out template))
            {
               return true;
            }
         }
         else
         {
            var heapKey = BuildCompositeKey(scopeId, currentLocale, key);

            if (_overrides.TryGetValue(heapKey, out template))
            {
               return true;
            }
         }

         currentLocale = LocaleTagNormalizer.GetParent(currentLocale);
      }

      template = null;
      return false;
   }

   private static string BuildCompositeKey(ReadOnlySpan<char> scopeId, ReadOnlySpan<char> normalizedLocale, ReadOnlySpan<char> key)
      => string.Create(scopeId.Length + normalizedLocale.Length + key.Length + 2, (scopeId.ToString(), normalizedLocale.ToString(), key.ToString()), static (dest, state) =>
      {
         WriteCompositeKey(state.Item1.AsSpan(), state.Item2.AsSpan(), state.Item3.AsSpan(), dest);
      });

   private static void WriteCompositeKey(
      ReadOnlySpan<char> scopeId,
      ReadOnlySpan<char> normalizedLocale,
      ReadOnlySpan<char> key,
      Span<char> destination)
   {
      var pos = 0;

      if (!scopeId.IsEmpty)
      {
         scopeId.CopyTo(destination);
         pos += scopeId.Length;
      }

      destination[pos++] = '\u001F';
      normalizedLocale.CopyTo(destination[pos..]);
      pos += normalizedLocale.Length;
      destination[pos++] = '\u001F';
      key.CopyTo(destination[pos..]);
   }
}
