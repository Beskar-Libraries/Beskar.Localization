using Beskar.Audit.Contracts.Interfaces;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Memory.Owners;

namespace Beskar.Localization.Audit;

/// <summary>
/// Bridges compiled Beskar.Localization catalogs and runtime overrides directly into <see cref="IAuditTemplateOverrideProvider"/>.
/// </summary>
public sealed class CatalogAuditTemplateOverrideProvider : IAuditTemplateOverrideProvider
{
   private const int StackKeyLimit = 128;

   private readonly ILocalizationCatalogRegistry _registry;
   private readonly ILocalizationOverrideProvider? _overrideProvider;
   private readonly string _keyPrefix;

   /// <summary>Initializes a new <see cref="CatalogAuditTemplateOverrideProvider"/>.</summary>
   public CatalogAuditTemplateOverrideProvider(
      ILocalizationCatalogRegistry registry,
      ILocalizationOverrideProvider? overrideProvider = null,
      string keyPrefix = "audit.")
   {
      ArgumentNullException.ThrowIfNull(registry);

      _registry = registry;
      _overrideProvider = overrideProvider;
      _keyPrefix = keyPrefix ?? string.Empty;
   }

   /// <inheritdoc />
   public string? TryGetTemplate(string eventCode, string normalizedLanguage)
   {
      if (string.IsNullOrWhiteSpace(eventCode))
      {
         return null;
      }

      var languageSpan = normalizedLanguage is null ? [] : normalizedLanguage.AsSpan();
      var eventSpan = eventCode.AsSpan();

      if (!string.IsNullOrEmpty(_keyPrefix))
      {
         var prefix = _keyPrefix.AsSpan();
         var totalLen = prefix.Length + eventSpan.Length;
         Span<char> stackBuf = stackalloc char[StackKeyLimit];
         using var owner = totalLen <= stackBuf.Length
            ? new SpanOwner<char>(stackBuf[..totalLen])
            : new SpanOwner<char>(totalLen, clearArray: false);

         prefix.CopyTo(owner.Span);
         eventSpan.CopyTo(owner.Span[prefix.Length..]);

         if (TryResolveTemplate(languageSpan, owner.Span, out var prefixedTemplate))
         {
            return prefixedTemplate;
         }
      }

      return TryResolveTemplate(languageSpan, eventSpan, out var directTemplate)
         ? directTemplate
         : null;
   }

   private bool TryResolveTemplate(ReadOnlySpan<char> language, ReadOnlySpan<char> key, out string? template)
   {
      if (_overrideProvider is not null
         && _overrideProvider.TryGetOverride(language, key, [], out var overridden))
      {
         template = overridden;
         return true;
      }

      if (_registry.TryFindCatalogForKey(key, out var catalog)
         && catalog is not null
         && catalog.TryGetRawTemplate(language, key, out var rawTemplate))
      {
         template = rawTemplate;
         return true;
      }

      template = null;
      return false;
   }
}
