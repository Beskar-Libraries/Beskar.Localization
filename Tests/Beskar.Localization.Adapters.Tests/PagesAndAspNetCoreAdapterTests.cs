using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Pages;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests;

public sealed class PagesAndAspNetCoreAdapterTests
{
   [Test]
   public async Task ResolvesExactLocalizedRoutesAvoidsSlugHijackingAndWritesSafeHtml()
   {
      var services = new ServiceCollection();
      services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance)
         .AddPagesLocalization(omitDefaultLocalePrefix: true, baseOrigin: "https://beskar.dev");

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var resolver = sp.GetRequiredService<LocalizedRouteResolver>();
      var formatter = sp.GetRequiredService<ILocalizationFormatter>();

      var parsedDe = resolver.ParsePath("/de/docs/intro");
      var parsedDefault = resolver.ParsePath("/docs/intro");
      var parsedSlug = resolver.ParsePath("/en-guide/intro");
      var parsedDeSlug = resolver.ParsePath("/de-overview");

      await Assert.That(parsedDe.Locale.Canonical).IsEqualTo("de");
      await Assert.That(parsedDe.LogicalPath).IsEqualTo("/docs/intro");
      await Assert.That(parsedDe.HadExplicitLocalePrefix).IsTrue();

      await Assert.That(parsedDefault.Locale.Canonical).IsEqualTo("en");
      await Assert.That(parsedDefault.HadExplicitLocalePrefix).IsFalse();

      await Assert.That(parsedSlug.Locale.Canonical).IsEqualTo("en");
      await Assert.That(parsedSlug.LogicalPath).IsEqualTo("/en-guide/intro");
      await Assert.That(parsedSlug.HadExplicitLocalePrefix).IsFalse();

      await Assert.That(parsedDeSlug.Locale.Canonical).IsEqualTo("en");
      await Assert.That(parsedDeSlug.LogicalPath).IsEqualTo("/de-overview");
      await Assert.That(parsedDeSlug.HadExplicitLocalePrefix).IsFalse();

      await Assert.That(() => resolver.ParsePath("/de/\r\ninjected")).Throws<ArgumentException>();
      await Assert.That(() => new LocalizedRouteResolver([LocaleTag.English], LocaleTag.English, baseOrigin: "https://bad\r\n.dev")).Throws<ArgumentException>();

      var pageCtx = resolver.CreatePageContext("/ar/docs/intro", formatter);
      await Assert.That(pageCtx.HtmlLang).IsEqualTo("ar");
      await Assert.That(pageCtx.HtmlDir).IsEqualTo("rtl");
      await Assert.That(pageCtx.CanonicalUrl).IsEqualTo("https://beskar.dev/ar/docs/intro");
      await Assert.That(pageCtx.AlternateLinks.Count).IsEqualTo(4);
      await Assert.That(pageCtx.AlternateLinks.Any(static l => l.HrefLang.Equals("qps-ploc", StringComparison.OrdinalIgnoreCase))).IsFalse();
      await Assert.That(pageCtx.AlternateLinks.Any(static l => l.HrefLang == "x-default" && l.Href == "https://beskar.dev/docs/intro")).IsTrue();

      var buf = new ArrayBufferWriter<byte>(512);
      HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(buf, pageCtx.Locale);
      HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(buf, pageCtx.CanonicalUrl);
      HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(buf, pageCtx.AlternateLinks);
      HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(
         buf,
         formatter,
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         AdapterCatalog.Keys.PagesGreeting,
         [LocalizationArgument.String("name", "<img src=x onerror=alert(1)>")]);

      var charBuf = new ArrayBufferWriter<char>(128);
      HtmlEscapedLocalizationWriter.WriteHtmlSafe(
         charBuf,
         formatter,
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         AdapterCatalog.Keys.PagesGreeting,
         [LocalizationArgument.String("name", "<b>Ada</b>")]);

      var html = Encoding.UTF8.GetString(buf.WrittenSpan);
      await Assert.That(html).Contains("<html lang=\"ar\" dir=\"rtl\">");
      await Assert.That(html).Contains("<link rel=\"canonical\" href=\"https://beskar.dev/ar/docs/intro\" />");
      await Assert.That(html).Contains("hreflang=\"x-default\"");
      await Assert.That(html).Contains("Hello &lt;img src=x onerror=alert(1)&gt;!");
      await Assert.That(charBuf.WrittenSpan.ToString()).IsEqualTo("Hello &lt;b&gt;Ada&lt;/b&gt;!");
   }

   [Test]
   public async Task NegotiatesAspNetCorePrecedenceBlocksPseudoLocalesByDefaultAndWritesProblemDetails()
   {
      var builder = WebApplication.CreateBuilder();
      builder.WebHost.UseTestServer();
      builder.Services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance)
         .AddAspNetCore();

      await using var app = builder.Build();
      app.UseBeskarLocalization();
      app.Run(async context =>
      {
         var accessor = context.RequestServices.GetRequiredService<ILocalizationContextAccessor>();
         var formatter = context.RequestServices.GetRequiredService<ILocalizationFormatter>();

         if (context.Request.Path == "/problem")
         {
            await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
               context,
               formatter,
               AdapterCatalog.Keys.ProblemForbiddenTitle,
               AdapterCatalog.Keys.ProblemForbiddenDetail,
               [LocalizationArgument.String("resource", "/admin")],
               statusCode: StatusCodes.Status403Forbidden,
               errors: new Dictionary<string, string[]> { ["role"] = ["admin required"] });
            return;
         }

         var ambientLocale = accessor.Current?.Locale.Canonical ?? "none";
         await context.Response.WriteAsync($"{context.GetLocale().Canonical}|{ambientLocale}");
      });

      await app.StartAsync();
      using var client = app.GetTestClient();

      var reqAccept = new HttpRequestMessage(HttpMethod.Get, "/");
      reqAccept.Headers.Add("Accept-Language", "de-AT;q=0.9, en;q=0.5");
      var resAccept = await client.SendAsync(reqAccept);
      var bodyAccept = await resAccept.Content.ReadAsStringAsync();

      await Assert.That(bodyAccept).IsEqualTo("de|de");
      await Assert.That(resAccept.Content.Headers.ContentLanguage).Contains("de");
      await Assert.That(resAccept.Headers.Vary).Contains("Accept-Language");

      var reqQueryOverridesHeader = new HttpRequestMessage(HttpMethod.Get, "/?lang=ar");
      reqQueryOverridesHeader.Headers.Add("X-Lang", "de");
      reqQueryOverridesHeader.Headers.Add("Accept-Language", "en");
      var resQuery = await client.SendAsync(reqQueryOverridesHeader);
      var bodyQuery = await resQuery.Content.ReadAsStringAsync();

      await Assert.That(bodyQuery).IsEqualTo("ar|ar");

      var reqCookieOverridesAccept = new HttpRequestMessage(HttpMethod.Get, "/");
      reqCookieOverridesAccept.Headers.Add("Cookie", "beskar_lang=de");
      reqCookieOverridesAccept.Headers.Add("Accept-Language", "ar");
      var resCookie = await client.SendAsync(reqCookieOverridesAccept);
      var bodyCookie = await resCookie.Content.ReadAsStringAsync();

      await Assert.That(bodyCookie).IsEqualTo("de|de");

      var reqPseudoBlocked = new HttpRequestMessage(HttpMethod.Get, "/?lang=qps-ploc");
      reqPseudoBlocked.Headers.Add("Accept-Language", "qps-ploc");
      var resPseudoBlocked = await client.SendAsync(reqPseudoBlocked);
      var bodyPseudoBlocked = await resPseudoBlocked.Content.ReadAsStringAsync();

      await Assert.That(bodyPseudoBlocked).IsEqualTo("en|en");

      var reqProblem = new HttpRequestMessage(HttpMethod.Get, "/problem");
      reqProblem.Headers.Add("Accept-Language", "de");
      var resProblem = await client.SendAsync(reqProblem);
      var bodyProblem = await resProblem.Content.ReadAsStringAsync();

      await Assert.That(resProblem.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
      await Assert.That(resProblem.Content.Headers.ContentType?.MediaType).IsEqualTo("application/problem+json");
      await Assert.That(bodyProblem).Contains("\"title\":\"Verboten\"");
      await Assert.That(bodyProblem).Contains("\"language\":\"de\"");
      await Assert.That(bodyProblem).Contains("admin required");
   }

   [Test]
   public async Task AllowsPseudoLocaleInAspNetCoreOnlyWhenExplicitlyEnabled()
   {
      var builder = WebApplication.CreateBuilder();
      builder.WebHost.UseTestServer();
      builder.Services
         .AddBeskarLocalization(o => o.EnablePseudoLocalization = true)
         .AddCatalog(AdapterCatalog.Instance)
         .AddAspNetCore(o => o.AllowPseudoLocales = true);

      await using var app = builder.Build();
      app.UseBeskarLocalization();
      app.Run(async context =>
      {
         await context.Response.WriteAsync(context.GetLocale().Canonical);
      });

      await app.StartAsync();
      using var client = app.GetTestClient();

      var res = await client.GetAsync("/?lang=qps-ploc");
      var body = await res.Content.ReadAsStringAsync();

      await Assert.That(body).IsEqualTo("qps-Ploc");
   }
}
