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
      var prefix = (keyPrefix ?? string.Empty).AsSpan();

      for (var i = 0; i < events.Count; i++)
      {
         var code = events[i].EventCode;

         if (hasLocale && HasEventTranslation(localizationCatalog, languageSpan, prefix, code.AsSpan()))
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

      for (var i = 0; i < events.Count; i++)
      {
         var code = events[i].EventCode;

         if (HasEventTranslationInRegistry(registry, languageSpan, prefix, code.AsSpan()))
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

   private static bool HasEventTranslation(
      ILocalizationCatalog catalog,
      ReadOnlySpan<char> language,
      ReadOnlySpan<char> prefix,
      ReadOnlySpan<char> eventCode)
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

         if (catalog.TryGetRawTemplate(language, owner.Span, out _))
         {
            return true;
         }
      }

      return catalog.TryGetRawTemplate(language, eventCode, out _);
   }

   private static bool HasEventTranslationInRegistry(
      ILocalizationCatalogRegistry registry,
      ReadOnlySpan<char> language,
      ReadOnlySpan<char> prefix,
      ReadOnlySpan<char> eventCode)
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
            && prefixedCatalog.ContainsLocale(language)
            && prefixedCatalog.TryGetRawTemplate(language, owner.Span, out _))
         {
            return true;
         }
      }

      return registry.TryFindCatalogForKey(eventCode, out var directCatalog)
         && directCatalog is not null
         && directCatalog.ContainsLocale(language)
         && directCatalog.TryGetRawTemplate(language, eventCode, out _);
   }
}
