using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.Negotiation;
using Beskar.Localization.Runtime;
using Beskar.Localization.Telemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Beskar.Localization.AspNetCore;

/// <summary>
/// Zero-reflection ASP.NET Core middleware negotiating request locales via query, cookie, header, and RFC 9110
/// <c>Accept-Language</c>, populating ambient <see cref="ILocalizationContext"/>, and writing safe response headers.
/// </summary>
public sealed class LocalizationMiddleware
{
   private readonly RequestDelegate _next;
   private readonly ILocalizationCatalogRegistry _registry;
   private readonly ILocalizationContextAccessor _accessor;
   private readonly RequestLocalizationOptions _options;
   private readonly LocalizationMetrics? _metrics;
   private readonly LocaleTag[] _negotiableLocales;

   /// <summary>Initializes a new <see cref="LocalizationMiddleware"/>.</summary>
   public LocalizationMiddleware(
      RequestDelegate next,
      ILocalizationCatalogRegistry registry,
      ILocalizationContextAccessor accessor,
      RequestLocalizationOptions? options = null,
      LocalizationMetrics? metrics = null)
   {
      ArgumentNullException.ThrowIfNull(next);
      ArgumentNullException.ThrowIfNull(registry);
      ArgumentNullException.ThrowIfNull(accessor);

      _next = next;
      _registry = registry;
      _accessor = accessor;
      _options = options ?? new RequestLocalizationOptions();
      _metrics = metrics;
      _negotiableLocales = BuildNegotiableLocales(registry.SupportedLocales, _options.AllowPseudoLocales);
   }

   /// <summary>Negotiates the request locale, pushes the ambient context, sets response headers, and invokes the next middleware.</summary>
   public async Task InvokeAsync(HttpContext httpContext)
   {
      ArgumentNullException.ThrowIfNull(httpContext);

      var locale = NegotiateRequestLocale(httpContext);
      _metrics?.RecordNegotiation();

      string? scopeId = null;

      if (_options.ScopeIdResolver is not null)
      {
         try
         {
            scopeId = _options.ScopeIdResolver(httpContext);
         }
         catch
         {
            // ignored
         }
      }

      var context = new LocalizationContext(locale, scopeId);
      httpContext.Items[typeof(ILocalizationContext)] = context;

      if (_options.WriteContentLanguageHeader && !httpContext.Response.HasStarted && !locale.IsEmpty)
      {
         httpContext.Response.Headers.ContentLanguage = locale.Canonical;
      }

      if (_options.WriteVaryAcceptLanguageHeader && !httpContext.Response.HasStarted)
      {
         AppendVaryAcceptLanguage(httpContext.Response.Headers);
      }

      using (_accessor.Push(context))
      {
         await _next(httpContext).ConfigureAwait(false);
      }
   }

   private LocaleTag NegotiateRequestLocale(HttpContext httpContext)
   {
      if (_options.CheckQueryString
         && !string.IsNullOrEmpty(_options.QueryParameterName)
         && httpContext.Request.Query.TryGetValue(_options.QueryParameterName, out var queryValues)
         && TryResolveFirstCandidate(queryValues, _negotiableLocales, out var queryMatched))
      {
         return queryMatched;
      }

      if (_options.CheckCookie
         && !string.IsNullOrEmpty(_options.CookieName)
         && httpContext.Request.Cookies.TryGetValue(_options.CookieName, out var cookieVal)
         && !string.IsNullOrEmpty(cookieVal)
         && TryResolveUntrustedCandidate(cookieVal.AsSpan(), _negotiableLocales, out var cookieMatched))
      {
         return cookieMatched;
      }

      if (_options.CheckHeader
         && !string.IsNullOrEmpty(_options.HeaderName)
         && httpContext.Request.Headers.TryGetValue(_options.HeaderName, out var headerValues)
         && TryResolveFirstCandidate(headerValues, _negotiableLocales, out var headerMatched))
      {
         return headerMatched;
      }

      if (_options.CheckAcceptLanguage
         && httpContext.Request.Headers.TryGetValue(HeaderNames.AcceptLanguage, out var acceptHeader)
         && acceptHeader.Count > 0)
      {
         var raw = acceptHeader.Count == 1 ? acceptHeader[0] : acceptHeader.ToString();

         if (!string.IsNullOrWhiteSpace(raw))
         {
            if (_options.AllowPseudoLocales)
            {
               return _registry.NegotiateAcceptLanguage(raw.AsSpan());
            }

            return AcceptLanguageNegotiator.Negotiate(
               raw.AsSpan(),
               _negotiableLocales,
               _registry.DefaultLocale);
         }
      }

      return _registry.DefaultLocale;
   }

   private static LocaleTag[] BuildNegotiableLocales(IReadOnlyList<LocaleTag> supported, bool allowPseudoLocales)
   {
      if (allowPseudoLocales)
      {
         return supported as LocaleTag[] ?? [.. supported];
      }

      var filtered = new List<LocaleTag>(supported.Count);

      for (var i = 0; i < supported.Count; i++)
      {
         if (!supported[i].IsPseudoLocale)
         {
            filtered.Add(supported[i]);
         }
      }

      return [.. filtered];
   }

   private static bool TryResolveFirstCandidate(
      StringValues values,
      ReadOnlySpan<LocaleTag> supported,
      out LocaleTag resolved)
   {
      for (var i = 0; i < values.Count; i++)
      {
         var candidate = values[i];

         if (!string.IsNullOrWhiteSpace(candidate)
            && TryResolveUntrustedCandidate(candidate.AsSpan(), supported, out resolved))
         {
            return true;
         }
      }

      resolved = default;
      return false;
   }

   private static bool TryResolveUntrustedCandidate(
      ReadOnlySpan<char> rawCandidate,
      ReadOnlySpan<LocaleTag> supported,
      out LocaleTag resolved)
   {
      if (rawCandidate.IsEmpty || rawCandidate.Length > LocaleTag.MaxLength)
      {
         resolved = default;
         return false;
      }

      for (var i = 0; i < rawCandidate.Length; i++)
      {
         var ch = rawCandidate[i];

         if (ch is '\r' or '\n' or '\0' || ch < ' ' || ch > 0x7E)
         {
            resolved = default;
            return false;
         }
      }

      return AcceptLanguageNegotiator.TryResolveLocale(rawCandidate, supported, out resolved);
   }

   private static void AppendVaryAcceptLanguage(IHeaderDictionary headers)
   {
      if (!headers.TryGetValue(HeaderNames.Vary, out var existing) || existing.Count == 0)
      {
         headers.Vary = HeaderNames.AcceptLanguage;
         return;
      }

      for (var i = 0; i < existing.Count; i++)
      {
         var val = existing[i];

         if (string.IsNullOrWhiteSpace(val))
         {
            continue;
         }

         var span = val.AsSpan();

         while (!span.IsEmpty)
         {
            var comma = span.IndexOf(',');
            var token = (comma >= 0 ? span[..comma] : span).Trim();

            if (token.Equals(HeaderNames.AcceptLanguage.AsSpan(), StringComparison.OrdinalIgnoreCase)
               || token.Equals("*".AsSpan(), StringComparison.Ordinal))
            {
               return;
            }

            if (comma < 0)
            {
               break;
            }

            span = span[(comma + 1)..];
         }
      }

      headers.Append(HeaderNames.Vary, HeaderNames.AcceptLanguage);
   }
}
