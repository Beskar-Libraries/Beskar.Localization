using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Runtime;
using Beskar.Localization.Telemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Primitives;
using RequestLocalizationOptions = Beskar.Localization.AspNetCore.RequestLocalizationOptions;

namespace Beskar.Localization.Adapters.Tests;

public sealed class AspNetCoreMiddlewareExhaustiveTests
{
   [Test]
   public async Task ValidatesNullGuardsAcrossAspNetCoreMiddlewareAndExtensions()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();
      RequestDelegate noop = static _ => Task.CompletedTask;

      await Assert.That(() => new LocalizationMiddleware(null!, registry, accessor)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizationMiddleware(noop, null!, accessor)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizationMiddleware(noop, registry, null!)).Throws<ArgumentNullException>();

      var middleware = new LocalizationMiddleware(noop, registry, accessor);

      await Assert.That(async () => await middleware.InvokeAsync(null!)).Throws<ArgumentNullException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).AddAspNetCore()).Throws<ArgumentNullException>();
      await Assert.That(() => ((IApplicationBuilder)null!).UseBeskarLocalization()).Throws<ArgumentNullException>();
      await Assert.That(() => ((HttpContext)null!).GetLocalizationContext()).Throws<ArgumentNullException>();
      await Assert.That(() => ((HttpContext)null!).GetLocale()).Throws<ArgumentNullException>();
   }

   [Test]
   [Arguments("?lang=ar", "de", "en", "de;q=0.9", "ar")]
   [Arguments("", "ar", "de", "en", "ar")]
   [Arguments("", "", "ar", "de", "ar")]
   [Arguments("", "", "", "ar;q=0.9, de;q=0.5", "ar")]
   [Arguments("", "", "", "", "en")]
   [Arguments("?lang=invalid_123456789", "de", "ar", "en", "de")]
   [Arguments("?lang=invalid_123456789", "invalid_123456789", "ar", "de", "ar")]
   [Arguments("?lang=invalid_123456789", "invalid_123456789", "invalid_123456789", "de;q=0.9", "de")]
   [Arguments("?lang=invalid_123456789&lang=de", "", "", "ar", "de")]
   [Arguments("?lang=fr", "es", "it", "pt", "en")]
   public async Task EnforcesFullSourcePrecedenceAndFallbackOnInvalidHigherPriorityCandidates(
      string queryString,
      string cookieLang,
      string headerLang,
      string acceptLanguage,
      string expectedCanonical)
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();
      var metrics = new LocalizationMetrics();
      var middleware = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor, new RequestLocalizationOptions(), metrics);

      var ctx = new DefaultHttpContext();

      if (!string.IsNullOrEmpty(queryString))
      {
         ctx.Request.QueryString = new QueryString(queryString);
      }

      if (!string.IsNullOrEmpty(cookieLang))
      {
         ctx.Request.Headers.Cookie = "beskar_lang=" + cookieLang;
      }

      if (!string.IsNullOrEmpty(headerLang))
      {
         ctx.Request.Headers["X-Lang"] = headerLang;
      }

      if (!string.IsNullOrEmpty(acceptLanguage))
      {
         ctx.Request.Headers.AcceptLanguage = acceptLanguage;
      }

      await middleware.InvokeAsync(ctx);

      await Assert.That(ctx.GetLocale().Canonical).IsEqualTo(expectedCanonical);
      await Assert.That(ctx.Response.Headers.ContentLanguage.ToString()).IsEqualTo(expectedCanonical);
      await Assert.That(ctx.Response.Headers.Vary.ToString()).Contains("Accept-Language");
      await Assert.That(metrics.NegotiationCount).IsEqualTo(1);
   }

   [Test]
   [Arguments(false, true, true, true, "ar")]
   [Arguments(false, false, true, true, "de")]
   [Arguments(false, false, false, true, "ar")]
   [Arguments(false, false, false, false, "en")]
   public async Task HonorsRequestLocalizationSourceToggleFlags(
      bool checkQuery,
      bool checkCookie,
      bool checkHeader,
      bool checkAccept,
      string expectedCanonical)
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();
      var options = new RequestLocalizationOptions
      {
         CheckQueryString = checkQuery,
         CheckCookie = checkCookie,
         CheckHeader = checkHeader,
         CheckAcceptLanguage = checkAccept
      };

      var middleware = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor, options);
      var ctx = new DefaultHttpContext();
      ctx.Request.QueryString = new QueryString("?lang=de");
      ctx.Request.Headers.Cookie = "beskar_lang=ar";
      ctx.Request.Headers["X-Lang"] = "de";
      ctx.Request.Headers.AcceptLanguage = "ar;q=0.9";

      await middleware.InvokeAsync(ctx);

      await Assert.That(ctx.GetLocale().Canonical).IsEqualTo(expectedCanonical);
   }

   [Test]
   public async Task SupportsCustomParameterCookieHeaderNamesAndDisablesEmptySourceNamesSafely()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();

      var customOpts = new RequestLocalizationOptions
      {
         QueryParameterName = "locale",
         CookieName = "app_loc",
         HeaderName = "X-Custom-Lang"
      };

      var customMw = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor, customOpts);

      var ctxQuery = new DefaultHttpContext();
      ctxQuery.Request.QueryString = new QueryString("?locale=de");
      await customMw.InvokeAsync(ctxQuery);
      await Assert.That(ctxQuery.GetLocale().Canonical).IsEqualTo("de");

      var ctxCookie = new DefaultHttpContext();
      ctxCookie.Request.Headers.Cookie = "app_loc=ar";
      await customMw.InvokeAsync(ctxCookie);
      await Assert.That(ctxCookie.GetLocale().Canonical).IsEqualTo("ar");

      var ctxHeader = new DefaultHttpContext();
      ctxHeader.Request.Headers["X-Custom-Lang"] = new StringValues(["bad_123456789", "de"]);
      await customMw.InvokeAsync(ctxHeader);
      await Assert.That(ctxHeader.GetLocale().Canonical).IsEqualTo("de");

      var emptyNameOpts = new RequestLocalizationOptions
      {
         QueryParameterName = string.Empty,
         CookieName = string.Empty,
         HeaderName = string.Empty,
         CheckAcceptLanguage = false
      };

      var emptyNameMw = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor, emptyNameOpts);
      var ctxEmpty = new DefaultHttpContext();
      ctxEmpty.Request.QueryString = new QueryString("?lang=de");
      ctxEmpty.Request.Headers.Cookie = "beskar_lang=de";
      ctxEmpty.Request.Headers["X-Lang"] = "de";

      await emptyNameMw.InvokeAsync(ctxEmpty);
      await Assert.That(ctxEmpty.GetLocale().Canonical).IsEqualTo("en");
   }

   [Test]
   [Arguments("de\r\nX-Evil:1")]
   [Arguments("de\n")]
   [Arguments("de\0")]
   [Arguments("de\t")]
   [Arguments("de\x7F")]
   [Arguments("de-ü")]
   [Arguments("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
   public async Task RejectsUnsafeUntrustedHeaderCandidatesAndFallsBackToAcceptLanguage(string maliciousCandidate)
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();
      var middleware = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor);

      var ctx = new DefaultHttpContext();
      ctx.Request.Headers["X-Lang"] = maliciousCandidate;
      ctx.Request.Headers.AcceptLanguage = "ar;q=0.9";

      await middleware.InvokeAsync(ctx);

      await Assert.That(ctx.GetLocale().Canonical).IsEqualTo("ar");
   }

   [Test]
   public async Task HandlesMultiValueAcceptLanguageWhitespaceAndAllowPseudoLocalesViaAcceptLanguage()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();

      var defaultMw = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor);
      var ctxMulti = new DefaultHttpContext();
      ctxMulti.Request.Headers.AcceptLanguage = new StringValues(["fr;q=0.9", "de;q=0.8"]);
      await defaultMw.InvokeAsync(ctxMulti);
      await Assert.That(ctxMulti.GetLocale().Canonical).IsEqualTo("de");

      var ctxWhitespace = new DefaultHttpContext();
      ctxWhitespace.Request.Headers.AcceptLanguage = "   ";
      await defaultMw.InvokeAsync(ctxWhitespace);
      await Assert.That(ctxWhitespace.GetLocale().Canonical).IsEqualTo("en");

      var pseudoMw = new LocalizationMiddleware(
         static _ => Task.CompletedTask,
         registry,
         accessor,
         new RequestLocalizationOptions { AllowPseudoLocales = true });

      var ctxPseudo = new DefaultHttpContext();
      ctxPseudo.Request.Headers.AcceptLanguage = "qps-ploc;q=0.9, en;q=0.5";
      await pseudoMw.InvokeAsync(ctxPseudo);
      await Assert.That(ctxPseudo.GetLocale().Canonical).IsEqualTo("qps-Ploc");
   }

   [Test]
   [Arguments("", "Accept-Language", 1)]
   [Arguments("Accept-Encoding", "Accept-Encoding,Accept-Language", 2)]
   [Arguments("accept-language", "accept-language", 1)]
   [Arguments("Accept-Encoding, Accept-Language", "Accept-Encoding, Accept-Language", 1)]
   [Arguments("*", "*", 1)]
   public async Task DeduplicatesVaryAcceptLanguageAndRespectsHeaderWriteToggles(
      string initialVary,
      string expectedContains,
      int expectedEntryCount)
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();
      var middleware = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor);

      var ctx = new DefaultHttpContext();

      if (!string.IsNullOrEmpty(initialVary))
      {
         ctx.Response.Headers.Vary = initialVary;
      }

      await middleware.InvokeAsync(ctx);

      await Assert.That(ctx.Response.Headers.Vary.Count).IsEqualTo(expectedEntryCount);
      await Assert.That(ctx.Response.Headers.Vary.ToString()).Contains(expectedContains);
   }

   [Test]
   public async Task SkipsResponseHeadersWhenDisabledOrResponseAlreadyStartedAndRestoresAmbientScopeOnThrow()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var accessor = new AmbientLocalizationContextAccessor();

      var noHeadersMw = new LocalizationMiddleware(
         static _ => Task.CompletedTask,
         registry,
         accessor,
         new RequestLocalizationOptions
         {
            WriteContentLanguageHeader = false,
            WriteVaryAcceptLanguageHeader = false
         });

      var ctxNoHeaders = new DefaultHttpContext();
      ctxNoHeaders.Request.QueryString = new QueryString("?lang=de");
      await noHeadersMw.InvokeAsync(ctxNoHeaders);
      await Assert.That(ctxNoHeaders.Response.Headers.ContainsKey("Content-Language")).IsFalse();
      await Assert.That(ctxNoHeaders.Response.Headers.ContainsKey("Vary")).IsFalse();

      var startedCtx = new DefaultHttpContext();
      startedCtx.Features.Set<IHttpResponseFeature>(new StartedHttpResponseFeature());
      startedCtx.Request.QueryString = new QueryString("?lang=de");
      var defaultMw = new LocalizationMiddleware(static _ => Task.CompletedTask, registry, accessor);
      await defaultMw.InvokeAsync(startedCtx);
      await Assert.That(startedCtx.Response.Headers.ContainsKey("Content-Language")).IsFalse();
      await Assert.That(startedCtx.Response.Headers.ContainsKey("Vary")).IsFalse();

      string? observedScope = null;
      var scopedMw = new LocalizationMiddleware(
         ctx =>
         {
            observedScope = accessor.Current?.ScopeId;
            throw new InvalidOperationException("downstream failure");
         },
         registry,
         accessor,
         new RequestLocalizationOptions { ScopeIdResolver = static _ => "tenant-42" });

      var throwingCtx = new DefaultHttpContext();
      throwingCtx.Request.QueryString = new QueryString("?lang=de");
      await Assert.That(async () => await scopedMw.InvokeAsync(throwingCtx)).Throws<InvalidOperationException>();
      await Assert.That(observedScope).IsEqualTo("tenant-42");
      await Assert.That(accessor.Current).IsNull();

      var uninitializedCtx = new DefaultHttpContext();
      uninitializedCtx.Items[typeof(ILocalizationContext)] = "wrong-type";
      await Assert.That(uninitializedCtx.GetLocalizationContext()).IsNull();
      await Assert.That(uninitializedCtx.GetLocale()).IsEqualTo(LocaleTag.English);
   }
}
