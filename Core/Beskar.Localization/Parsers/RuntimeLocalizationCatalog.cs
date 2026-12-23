using System.Buffers;
using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Formatting;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Parsers;

/// <summary>
/// Immutable, lock-free <see cref="FrozenDictionary{TKey, TValue}"/>-backed runtime <see cref="ILocalizationCatalog"/>
/// constructed from parsed JSON/PO files or in-memory translation dictionaries.
/// </summary>
public sealed class RuntimeLocalizationCatalog : ILocalizationCatalog
{
   private readonly FrozenDictionary<string, FrozenDictionary<string, CatalogEntryRecord>> _byLocale;
   private readonly FrozenSet<string> _allKeys;
   private readonly LocaleTag[] _supportedLocales;
   private readonly LocaleDescriptor[] _localeDescriptors;
   private readonly CatalogKeyDescriptor[] _keyDescriptors;
   private readonly KeyValuePair<string, string>[] _aliases;
   private readonly KeyValuePair<string, string>[] _fallbacks;

   /// <inheritdoc />
   public string CatalogName { get; }

   /// <inheritdoc />
   public LocaleTag DefaultLocale { get; }

   /// <inheritdoc />
   public IReadOnlyList<LocaleTag> SupportedLocales => _supportedLocales;

   /// <inheritdoc />
   public IReadOnlyList<LocaleDescriptor> LocaleDescriptors => _localeDescriptors;

   /// <inheritdoc />
   public IReadOnlyList<CatalogKeyDescriptor> KeyDescriptors => _keyDescriptors;

   /// <summary>Initializes an immutable runtime catalog from parsed per-locale <see cref="CatalogEntryRecord"/> maps.</summary>
   public RuntimeLocalizationCatalog(
      string catalogName,
      LocaleTag defaultLocale,
      IReadOnlyDictionary<LocaleTag, IReadOnlyDictionary<string, CatalogEntryRecord>> entriesByLocale,
      IReadOnlyDictionary<string, string>? aliases = null,
      IReadOnlyDictionary<string, string>? customFallbacks = null)
   {
      ArgumentException.ThrowIfNullOrWhiteSpace(catalogName);
      ArgumentNullException.ThrowIfNull(entriesByLocale);

      CatalogName = catalogName;
      DefaultLocale = defaultLocale.IsEmpty ? LocaleTag.English : defaultLocale;

      _aliases = aliases is null
         ? []
         : aliases.Select(static p => new KeyValuePair<string, string>(
            LocaleTag.TryParse(p.Key, CultureInfo.InvariantCulture, out var k) ? k.Normalized : p.Key.ToLowerInvariant(),
            LocaleTag.TryParse(p.Value, CultureInfo.InvariantCulture, out var v) ? v.Normalized : p.Value.ToLowerInvariant())).ToArray();

      _fallbacks = customFallbacks is null
         ? []
         : customFallbacks.Select(static p => new KeyValuePair<string, string>(
            LocaleTag.TryParse(p.Key, CultureInfo.InvariantCulture, out var k) ? k.Normalized : p.Key.ToLowerInvariant(),
            LocaleTag.TryParse(p.Value, CultureInfo.InvariantCulture, out var v) ? v.Normalized : p.Value.ToLowerInvariant())).ToArray();

      var localeMap = new Dictionary<string, FrozenDictionary<string, CatalogEntryRecord>>(entriesByLocale.Count, StringComparer.Ordinal);
      var supportedList = new List<LocaleTag>(entriesByLocale.Count);
      var keySet = new HashSet<string>(StringComparer.Ordinal);

      foreach (var pair in entriesByLocale)
      {
         supportedList.Add(pair.Key);
         localeMap[pair.Key.Normalized] = pair.Value.ToFrozenDictionary(StringComparer.Ordinal);

         foreach (var entryKey in pair.Value.Keys)
         {
            keySet.Add(entryKey);
         }
      }

      supportedList.Sort();
      _supportedLocales = [.. supportedList];
      _byLocale = localeMap.ToFrozenDictionary(StringComparer.Ordinal);
      _allKeys = keySet.ToFrozenSet(StringComparer.Ordinal);

      var defaultKeyCount = _byLocale.TryGetValue(DefaultLocale.Normalized, out var defaultEntries)
         ? defaultEntries.Count
         : _allKeys.Count;

      var descriptors = new LocaleDescriptor[_supportedLocales.Length];

      for (var i = 0; i < _supportedLocales.Length; i++)
      {
         var loc = _supportedLocales[i];
         var translated = 0;

         if (_byLocale.TryGetValue(loc.Normalized, out var bucket))
         {
            if (defaultEntries is not null)
            {
               foreach (var defaultKey in defaultEntries.Keys)
               {
                  if (bucket.ContainsKey(defaultKey))
                  {
                     translated++;
                  }
               }
            }
            else
            {
               translated = bucket.Count;
            }
         }

         descriptors[i] = new LocaleDescriptor(
            loc,
            loc.Direction,
            loc == DefaultLocale,
            defaultKeyCount,
            translated,
            BuildFallbackChain(loc));
      }

      _localeDescriptors = descriptors;

      var keyDescs = new CatalogKeyDescriptor[_allKeys.Count];
      var idx = 0;

      foreach (var key in _allKeys.OrderBy(static k => k, StringComparer.Ordinal))
      {
         string? desc = null;

         if (defaultEntries is not null && defaultEntries.TryGetValue(key, out var rec))
         {
            desc = rec.Description;
         }

         keyDescs[idx++] = new CatalogKeyDescriptor(key, key, string.Empty, [], false, false, desc);
      }

      _keyDescriptors = keyDescs;
   }

   /// <summary>Creates a <see cref="RuntimeLocalizationCatalog"/> from simple string dictionaries keyed by locale tag and message key.</summary>
   public static RuntimeLocalizationCatalog FromStrings(
      string catalogName,
      string defaultLocale,
      IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> translations,
      IReadOnlyDictionary<string, string>? aliases = null,
      IReadOnlyDictionary<string, string>? customFallbacks = null)
   {
      ArgumentNullException.ThrowIfNull(translations);

      var parsed = new Dictionary<LocaleTag, IReadOnlyDictionary<string, CatalogEntryRecord>>(translations.Count);

      foreach (var pair in translations)
      {
         var tag = LocaleTag.Parse(pair.Key, CultureInfo.InvariantCulture);
         var map = new Dictionary<string, CatalogEntryRecord>(pair.Value.Count, StringComparer.Ordinal);

         foreach (var kv in pair.Value)
         {
            map[kv.Key] = new CatalogEntryRecord(kv.Key, kv.Value);
         }

         parsed[tag] = map;
      }

      return new RuntimeLocalizationCatalog(catalogName, LocaleTag.Parse(defaultLocale, CultureInfo.InvariantCulture), parsed, aliases, customFallbacks);
   }

   /// <inheritdoc />
   public bool ContainsLocale(ReadOnlySpan<char> locale)
   {
      Span<char> norm = stackalloc char[LocaleTag.MaxLength];

      if (locale.Length > norm.Length || !LocaleTagNormalizer.TryNormalize(locale, norm, out var len))
      {
         return false;
      }

      return _byLocale.GetAlternateLookup<ReadOnlySpan<char>>().ContainsKey(norm[..len]);
   }

   /// <inheritdoc />
   public bool ContainsKey(ReadOnlySpan<char> key)
      => _allKeys.GetAlternateLookup<ReadOnlySpan<char>>().Contains(key);

   /// <inheritdoc />
   public LocaleTag ResolveLocale(ReadOnlySpan<char> requestedLocale)
      => AcceptLanguageNegotiator.TryResolveLocale(requestedLocale, _supportedLocales, out var resolved, _aliases, _fallbacks)
         ? resolved
         : DefaultLocale;

   /// <inheritdoc />
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<char> acceptLanguageHeader)
      => AcceptLanguageNegotiator.Negotiate(acceptLanguageHeader, _supportedLocales, DefaultLocale, _aliases, _fallbacks);

   /// <inheritdoc />
   public LocaleTag NegotiateAcceptLanguage(ReadOnlySpan<byte> acceptLanguageHeaderUtf8)
      => AcceptLanguageNegotiator.NegotiateUtf8(acceptLanguageHeaderUtf8, _supportedLocales, DefaultLocale, _aliases, _fallbacks);

   /// <inheritdoc />
   public bool TryFormat(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, IBufferWriter<char> writer)
      => TryFormat(locale, key, [], writer);

   /// <inheritdoc />
   public bool TryFormatUtf8(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, IBufferWriter<byte> writer)
      => TryFormatUtf8(locale, key, [], writer);

   /// <inheritdoc />
   public bool TryFormat(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<char> writer)
   {
      ArgumentNullException.ThrowIfNull(writer);

      if (!TryGetRawTemplate(locale, key, out var template))
      {
         return false;
      }

      if (arguments.IsEmpty && template.AsSpan().IndexOfAny('{', '}') < 0)
      {
         LocalizationBufferWriter.WriteLiteral(writer, template.AsSpan());
         return true;
      }

      var resolvedLocale = ResolveLocale(locale);
      RuntimeMessageFormatter.Format(template.AsSpan(), resolvedLocale.Canonical.AsSpan(), arguments, writer);
      return true;
   }

   /// <inheritdoc />
   public bool TryFormatUtf8(
      ReadOnlySpan<char> locale,
      ReadOnlySpan<char> key,
      ReadOnlySpan<LocalizationArgument> arguments,
      IBufferWriter<byte> writer)
   {
      ArgumentNullException.ThrowIfNull(writer);

      if (!TryGetRawTemplate(locale, key, out var template))
      {
         return false;
      }

      if (arguments.IsEmpty && template.AsSpan().IndexOfAny('{', '}') < 0)
      {
         LocalizationBufferWriter.WriteTextUtf8(writer, template.AsSpan());
         return true;
      }

      var resolvedLocale = ResolveLocale(locale);
      RuntimeMessageFormatter.FormatUtf8(template.AsSpan(), resolvedLocale.Canonical.AsSpan(), arguments, writer);
      return true;
   }

   /// <inheritdoc />
   public bool TryGetRawTemplate(ReadOnlySpan<char> locale, ReadOnlySpan<char> key, [NotNullWhen(true)] out string? template)
   {
      var resolved = ResolveLocale(locale);

      if (_byLocale.TryGetValue(resolved.Normalized, out var bucket)
         && bucket.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out var entry))
      {
         template = entry.Template;
         return true;
      }

      if (resolved != DefaultLocale
         && _byLocale.TryGetValue(DefaultLocale.Normalized, out var defaultBucket)
         && defaultBucket.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(key, out var defaultEntry))
      {
         template = defaultEntry.Template;
         return true;
      }

      template = null;
      return false;
   }

   /// <inheritdoc />
   public string GetString(ReadOnlySpan<char> locale, ReadOnlySpan<char> key)
      => TryGetRawTemplate(locale, key, out var template) ? template : key.ToString();

   /// <inheritdoc />
   public CatalogCoverageReport GetCoverageReport()
   {
      var defaultKeys = _byLocale.TryGetValue(DefaultLocale.Normalized, out var defaultBucket)
         ? defaultBucket.Keys
         : [.. _allKeys];

      var missing = new Dictionary<LocaleTag, IReadOnlyList<string>>();

      for (var i = 0; i < _supportedLocales.Length; i++)
      {
         var loc = _supportedLocales[i];

         if (!_byLocale.TryGetValue(loc.Normalized, out var bucket))
         {
            continue;
         }

         var missingForLocale = new List<string>();

         for (var k = 0; k < defaultKeys.Length; k++)
         {
            if (!bucket.ContainsKey(defaultKeys[k]))
            {
               missingForLocale.Add(defaultKeys[k]);
            }
         }

         if (missingForLocale.Count > 0)
         {
            missing[loc] = missingForLocale;
         }
      }

      return new CatalogCoverageReport(CatalogName, DefaultLocale, defaultKeys.Length, _localeDescriptors, missing);
   }

   private IReadOnlyList<LocaleTag> BuildFallbackChain(LocaleTag start)
   {
      var chain = new List<LocaleTag> { start };
      var seen = new HashSet<string>(StringComparer.Ordinal) { start.Normalized };
      var current = start;

      for (var i = 0; i < 8; i++)
      {
         if (TryFindCustomFallback(current.Normalized, out var customNext)
            && LocaleTag.TryParse(customNext, CultureInfo.InvariantCulture, out var customTag)
            && seen.Add(customTag.Normalized))
         {
            chain.Add(customTag);
            current = customTag;
            continue;
         }

         var parent = current.GetParent();

         if (parent.IsEmpty || !seen.Add(parent.Normalized))
         {
            break;
         }

         chain.Add(parent);
         current = parent;
      }

      if (seen.Add(DefaultLocale.Normalized))
      {
         chain.Add(DefaultLocale);
      }

      return chain;
   }

   private bool TryFindCustomFallback(string normalizedSource, out string target)
   {
      for (var i = 0; i < _fallbacks.Length; i++)
      {
         if (string.Equals(_fallbacks[i].Key, normalizedSource, StringComparison.OrdinalIgnoreCase))
         {
            target = _fallbacks[i].Value;
            return true;
         }
      }

      target = string.Empty;
      return false;
   }
}
