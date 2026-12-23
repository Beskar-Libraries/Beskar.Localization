using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;

namespace Beskar.Localization.Pages;

/// <summary>
/// Span-first localized URL path parser and <c>hreflang</c> alternate link builder for Beskar.Pages static sites and SSR routes.
/// </summary>
public sealed class LocalizedRouteResolver
{
   private readonly LocaleTag[] _supportedLocales;
   private readonly LocaleTag _defaultLocale;
   private readonly bool _omitDefaultLocalePrefix;
   private readonly string _baseOrigin;

   /// <summary>Gets the supported locales configured for route resolution.</summary>
   public IReadOnlyList<LocaleTag> SupportedLocales => _supportedLocales;

   /// <summary>Gets the default fallback locale.</summary>
   public LocaleTag DefaultLocale => _defaultLocale;

   /// <summary>Initializes a new <see cref="LocalizedRouteResolver"/>.</summary>
   public LocalizedRouteResolver(
      IReadOnlyList<LocaleTag> supportedLocales,
      LocaleTag defaultLocale,
      bool omitDefaultLocalePrefix = true,
      string baseOrigin = "")
   {
      ArgumentNullException.ThrowIfNull(supportedLocales);

      if (!string.IsNullOrEmpty(baseOrigin) && ContainsControlChars(baseOrigin.AsSpan()))
      {
         throw new ArgumentException("Base origin must not contain control characters.", nameof(baseOrigin));
      }

      _supportedLocales = [.. supportedLocales];
      _defaultLocale = defaultLocale.IsEmpty ? LocaleTag.English : defaultLocale;
      _omitDefaultLocalePrefix = omitDefaultLocalePrefix;
      _baseOrigin = string.IsNullOrWhiteSpace(baseOrigin) ? string.Empty : baseOrigin.Trim().TrimEnd('/');
   }

   /// <summary>
   /// Extracts an exact matching leading BCP-47 locale segment from <paramref name="requestPath"/>
   /// (for example, <c>"/de/docs/intro"</c> -> locale <c>de</c>, logical path <c>"/docs/intro"</c>).
   /// </summary>
   public (LocaleTag Locale, string LogicalPath, bool HadExplicitLocalePrefix) ParsePath(ReadOnlySpan<char> requestPath)
   {
      if (ContainsControlChars(requestPath))
      {
         throw new ArgumentException("Request path must not contain control characters.", nameof(requestPath));
      }

      var trimmed = requestPath.Trim();

      if (trimmed.IsEmpty || trimmed.Equals("/", StringComparison.Ordinal))
      {
         return (_defaultLocale, "/", false);
      }

      var withoutLeadingSlash = trimmed[0] == '/' ? trimmed[1..] : trimmed;
      var slashIdx = withoutLeadingSlash.IndexOf('/');
      var firstSegment = slashIdx >= 0 ? withoutLeadingSlash[..slashIdx] : withoutLeadingSlash;

      if (!firstSegment.IsEmpty && TryMatchSupportedLocaleExact(firstSegment, out var matched))
      {
         var rest = slashIdx >= 0 ? withoutLeadingSlash[slashIdx..].ToString() : "/";
         return (matched, string.IsNullOrEmpty(rest) ? "/" : rest, true);
      }

      var normalizedPath = trimmed[0] == '/' ? trimmed.ToString() : "/" + trimmed.ToString();
      return (_defaultLocale, normalizedPath, false);
   }

   /// <summary>Builds a localized URL for <paramref name="logicalPath"/> in <paramref name="locale"/>.</summary>
   public string BuildLocalizedUrl(LocaleTag locale, ReadOnlySpan<char> logicalPath, bool includeOrigin = false)
   {
      var effectiveLocale = locale.IsEmpty ? _defaultLocale : locale;
      var cleanPath = NormalizeLogicalPath(logicalPath);
      var prefix = includeOrigin ? _baseOrigin : string.Empty;

      if (_omitDefaultLocalePrefix && effectiveLocale == _defaultLocale)
      {
         return string.Concat(prefix, cleanPath);
      }

      var localeSeg = effectiveLocale.Normalized;
      return cleanPath == "/"
         ? string.Concat(prefix, "/", localeSeg, "/")
         : string.Concat(prefix, "/", localeSeg, cleanPath);
   }

   /// <summary>Builds SEO <c>hreflang</c> alternate links (including <c>x-default</c>) for supported locales.</summary>
   public IReadOnlyList<AlternateLocaleLink> BuildAlternateLinks(
      ReadOnlySpan<char> logicalPath,
      bool includeOrigin = true,
      bool excludePseudoLocales = true)
   {
      var links = new List<AlternateLocaleLink>(_supportedLocales.Length + 1);

      for (var i = 0; i < _supportedLocales.Length; i++)
      {
         var loc = _supportedLocales[i];

         if (excludePseudoLocales && loc.IsPseudoLocale)
         {
            continue;
         }

         links.Add(new AlternateLocaleLink(
            loc.Canonical,
            BuildLocalizedUrl(loc, logicalPath, includeOrigin),
            loc == _defaultLocale));
      }

      links.Add(new AlternateLocaleLink(
         "x-default",
         BuildLocalizedUrl(_defaultLocale, logicalPath, includeOrigin),
         true));

      return links;
   }

   /// <summary>Parses <paramref name="requestPath"/> and constructs a complete <see cref="LocalizedPageContext"/>.</summary>
   public LocalizedPageContext CreatePageContext(
      ReadOnlySpan<char> requestPath,
      ILocalizationFormatter formatter,
      bool includeOrigin = true,
      bool excludePseudoLocales = true,
      string? scopeId = null)
   {
      ArgumentNullException.ThrowIfNull(formatter);

      var (locale, logicalPath, _) = ParsePath(requestPath);
      var canonicalUrl = BuildLocalizedUrl(locale, logicalPath.AsSpan(), includeOrigin);
      var alternates = BuildAlternateLinks(logicalPath.AsSpan(), includeOrigin, excludePseudoLocales);
      return new LocalizedPageContext(locale, canonicalUrl, alternates, formatter, scopeId);
   }

   private bool TryMatchSupportedLocaleExact(ReadOnlySpan<char> segment, out LocaleTag matched)
   {
      Span<char> normBuf = stackalloc char[LocaleTag.MaxLength];

      if (segment.Length > normBuf.Length || !LocaleTagNormalizer.TryNormalize(segment, normBuf, out var len))
      {
         matched = default;
         return false;
      }

      var normalized = normBuf[..len];

      for (var i = 0; i < _supportedLocales.Length; i++)
      {
         if (normalized.Equals(_supportedLocales[i].Normalized.AsSpan(), StringComparison.Ordinal))
         {
            matched = _supportedLocales[i];
            return true;
         }
      }

      matched = default;
      return false;
   }

   private static string NormalizeLogicalPath(ReadOnlySpan<char> path)
   {
      if (ContainsControlChars(path))
      {
         throw new ArgumentException("Logical page path must not contain control characters.", nameof(path));
      }

      var trimmed = path.Trim();

      if (trimmed.IsEmpty || trimmed.Equals("/", StringComparison.Ordinal))
      {
         return "/";
      }

      return trimmed[0] == '/' ? trimmed.ToString() : "/" + trimmed.ToString();
   }

   private static bool ContainsControlChars(ReadOnlySpan<char> span)
   {
      for (var i = 0; i < span.Length; i++)
      {
         var ch = span[i];

         if (ch < ' ' || ch == '\x7F')
         {
            return true;
         }
      }

      return false;
   }
}
