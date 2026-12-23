using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Memory.Owners;

namespace Beskar.Localization.Audit;

/// <summary>
/// Verifies translation completeness of every event in an <see cref="IAuditEventCatalog"/> against an
/// <see cref="ILocalizationCatalog"/> or <see cref="ILocalizationCatalogRegistry"/>.
/// </summary>
public static class AuditLocalizationCoverageBridge
{
   private const int StackKeyLimit = 128;

   /// <summary>Computes an <see cref="AuditTranslationCoverage"/> report for <paramref name="language"/> against a single <see cref="ILocalizationCatalog"/>.</summary>
   public static AuditTranslationCoverage ComputeCoverage(
      IAuditEventCatalog auditCatalog,
      ILocalizationCatalog localizationCatalog,
      string language,
      string keyPrefix = "audit.")
   {
      ArgumentNullException.ThrowIfNull(auditCatalog);
      ArgumentNullException.ThrowIfNull(localizationCatalog);
      ArgumentException.ThrowIfNullOrWhiteSpace(language);

      var events = auditCatalog.Events;
      var missing = new List<string>();
      var translated = 0;
      var languageSpan = language.AsSpan();
      var hasLocale = localizationCatalog.ContainsLocale(languageSpan);
      var missingInLocale = hasLocale ? BuildMissingKeySet(localizationCatalog, languageSpan) : null;
      var prefix = (keyPrefix ?? string.Empty).AsSpan();

      for (var i = 0; i < events.Count; i++)
      {
         var code = events[i].EventCode;

         if (hasLocale && HasEventTranslation(localizationCatalog, languageSpan, prefix, code.AsSpan(), missingInLocale))
         {
            translated++;
         }
         else
         {
            missing.Add(code);
         }
      }

      return new AuditTranslationCoverage(language, translated, events.Count, missing);
   }

   /// <summary>Computes an <see cref="AuditTranslationCoverage"/> report for <paramref name="language"/> across all catalogs in <paramref name="registry"/>.</summary>
   public static AuditTranslationCoverage ComputeCoverage(
      IAuditEventCatalog auditCatalog,
      ILocalizationCatalogRegistry registry,
      string language,
      string keyPrefix = "audit.")
   {
      ArgumentNullException.ThrowIfNull(auditCatalog);
      ArgumentNullException.ThrowIfNull(registry);
      ArgumentException.ThrowIfNullOrWhiteSpace(language);

      var events = auditCatalog.Events;
      var missing = new List<string>();
      var translated = 0;
      var languageSpan = language.AsSpan();
      var prefix = (keyPrefix ?? string.Empty).AsSpan();
      var missingCache = new Dictionary<ILocalizationCatalog, HashSet<string>?>(ReferenceEqualityComparer.Instance);

      for (var i = 0; i < events.Count; i++)
      {
         var code = events[i].EventCode;

         if (HasEventTranslationInRegistry(registry, languageSpan, prefix, code.AsSpan(), missingCache))
         {
            translated++;
         }
         else
         {
            missing.Add(code);
         }
      }

      return new AuditTranslationCoverage(language, translated, events.Count, missing);
   }

   private static HashSet<string>? BuildMissingKeySet(ILocalizationCatalog catalog, ReadOnlySpan<char> language)
   {
      var resolved = catalog.ResolveLocale(language);
      var report = catalog.GetCoverageReport();

      if (!report.MissingKeysByLocale.TryGetValue(resolved, out var missingList) || missingList.Count == 0)
      {
         return null;
      }

      var set = new HashSet<string>(missingList.Count, StringComparer.Ordinal);

      for (var i = 0; i < missingList.Count; i++)
      {
         set.Add(missingList[i]);
      }

      return set;
   }

   private static bool IsKeyTranslatedInLocale(
      ILocalizationCatalog catalog,
      ReadOnlySpan<char> language,
      ReadOnlySpan<char> key,
      HashSet<string>? missingInLocale)
   {
      if (!catalog.ContainsKey(key))
      {
         return false;
      }

      if (missingInLocale is not null && missingInLocale.GetAlternateLookup<ReadOnlySpan<char>>().Contains(key))
      {
         return false;
      }

      return catalog.TryGetRawTemplate(language, key, out _);
   }

   private static bool HasEventTranslation(
      ILocalizationCatalog catalog,
      ReadOnlySpan<char> language,
      ReadOnlySpan<char> prefix,
      ReadOnlySpan<char> eventCode,
      HashSet<string>? missingInLocale)
   {
      if (!prefix.IsEmpty)
      {
         var totalLen = prefix.Length + eventCode.Length;
         Span<char> stackBuf = stackalloc char[StackKeyLimit];
         using var owner = totalLen <= stackBuf.Length
            ? new SpanOwner<char>(stackBuf[..totalLen])
            : new SpanOwner<char>(totalLen, clearArray: false);

         prefix.CopyTo(owner.Span);
         eventCode.CopyTo(owner.Span[prefix.Length..]);

         if (IsKeyTranslatedInLocale(catalog, language, owner.Span, missingInLocale))
         {
            return true;
         }
      }

      return IsKeyTranslatedInLocale(catalog, language, eventCode, missingInLocale);
   }

   private static bool HasEventTranslationInRegistry(
      ILocalizationCatalogRegistry registry,
      ReadOnlySpan<char> language,
      ReadOnlySpan<char> prefix,
      ReadOnlySpan<char> eventCode,
      Dictionary<ILocalizationCatalog, HashSet<string>?> missingCache)
   {
      if (!prefix.IsEmpty)
      {
         var totalLen = prefix.Length + eventCode.Length;
         Span<char> stackBuf = stackalloc char[StackKeyLimit];
         using var owner = totalLen <= stackBuf.Length
            ? new SpanOwner<char>(stackBuf[..totalLen])
            : new SpanOwner<char>(totalLen, clearArray: false);

         prefix.CopyTo(owner.Span);
         eventCode.CopyTo(owner.Span[prefix.Length..]);

         if (registry.TryFindCatalogForKey(owner.Span, out var prefixedCatalog)
            && prefixedCatalog is not null
            && prefixedCatalog.ContainsLocale(language))
         {
            var missing = GetOrBuildMissingSet(prefixedCatalog, language, missingCache);

            if (IsKeyTranslatedInLocale(prefixedCatalog, language, owner.Span, missing))
            {
               return true;
            }
         }
      }

      if (registry.TryFindCatalogForKey(eventCode, out var directCatalog)
         && directCatalog is not null
         && directCatalog.ContainsLocale(language))
      {
         var missing = GetOrBuildMissingSet(directCatalog, language, missingCache);
         return IsKeyTranslatedInLocale(directCatalog, language, eventCode, missing);
      }

      return false;
   }

   private static HashSet<string>? GetOrBuildMissingSet(
      ILocalizationCatalog catalog,
      ReadOnlySpan<char> language,
      Dictionary<ILocalizationCatalog, HashSet<string>?> cache)
   {
      if (!cache.TryGetValue(catalog, out var missing))
      {
         missing = BuildMissingKeySet(catalog, language);
         cache[catalog] = missing;
      }

      return missing;
   }
}
