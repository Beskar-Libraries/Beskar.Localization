using Microsoft.AspNetCore.Http;

namespace Beskar.Localization.AspNetCore;

/// <summary>
/// Configuration options governing HTTP request locale negotiation, precedence, pseudo-locale gating, and response headers.
/// </summary>
public sealed class RequestLocalizationOptions
{
   /// <summary>Gets or sets whether query string overrides (for example, <c>?lang=de</c>) are inspected.</summary>
   public bool CheckQueryString { get; set; } = true;

   /// <summary>Gets or sets the query string parameter name (default <c>"lang"</c>).</summary>
   public string QueryParameterName { get; set; } = "lang";

   /// <summary>Gets or sets whether cookies are inspected for explicit user locale preferences.</summary>
   public bool CheckCookie { get; set; } = true;

   /// <summary>Gets or sets the cookie name (default <c>"beskar_lang"</c>).</summary>
   public string CookieName { get; set; } = "beskar_lang";

   /// <summary>Gets or sets whether an explicit request override header is inspected.</summary>
   public bool CheckHeader { get; set; } = true;

   /// <summary>Gets or sets the explicit override header name (default <c>"X-Lang"</c>).</summary>
   public string HeaderName { get; set; } = "X-Lang";

   /// <summary>Gets or sets whether the RFC 9110 <c>Accept-Language</c> request header is negotiated.</summary>
   public bool CheckAcceptLanguage { get; set; } = true;

   /// <summary>Gets or sets whether untrusted HTTP requests are allowed to negotiate pseudo-locales such as <c>qps-ploc</c> (default <see langword="false"/>).</summary>
   public bool AllowPseudoLocales { get; set; }

   /// <summary>Gets or sets whether <c>Content-Language</c> is written to the HTTP response.</summary>
   public bool WriteContentLanguageHeader { get; set; } = true;

   /// <summary>Gets or sets whether <c>Vary: Accept-Language</c> is appended to the HTTP response for safe CDN caching.</summary>
   public bool WriteVaryAcceptLanguageHeader { get; set; } = true;

   /// <summary>Gets or sets an optional delegate extracting a per-tenant override scope identifier from the active <see cref="HttpContext"/>.</summary>
   public Func<HttpContext, string?>? ScopeIdResolver { get; set; }
}
