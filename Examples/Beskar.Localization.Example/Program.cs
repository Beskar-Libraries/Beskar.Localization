using System.Buffers;
using System.Globalization;
using System.Text;
using Beskar.Audit.Contracts.Enums;
using Beskar.Audit.Contracts.Models;
using Beskar.Audit.Contracts.Primitives;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Audit;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Example;
using Beskar.Localization.Pages;
using Beskar.Localization.Pipelines;
using Beskar.Localization.Runtime;
using Beskar.Pipelines.Contracts.Interfaces;
using Beskar.Pipelines.DependencyInjection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

Console.OutputEncoding = Encoding.UTF8;

Console.WriteLine("=== 1. Compile-Time Strongly-Typed JSON Catalog (Char + UTF-8 IBufferWriter) ===");
var deBound = AppMessages.FromAcceptLanguage("de-CH;q=0.9, en;q=0.5");
Console.WriteLine($"Negotiated 'de-CH;q=0.9, en;q=0.5' -> {deBound.Tag} (dir={deBound.Direction})");
Console.WriteLine($"Auth error (zero-alloc literal): {deBound.Auth.Errors.InvalidToken()}");

var charWriter = new ArrayBufferWriter<char>(256);
var utf8Writer = new ArrayBufferWriter<byte>(256);
var placedAt = new DateTimeOffset(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);

deBound.Cart.WriteTotal(charWriter, 42, 129.95m, placedAt);
deBound.Cart.WriteTotalUtf8(utf8Writer, 42, 129.95m, placedAt);
Console.WriteLine($"Char IBufferWriter: {charWriter.WrittenSpan.ToString()}");
Console.WriteLine($"UTF-8 IBufferWriter: {Encoding.UTF8.GetString(utf8Writer.WrittenSpan)}");

Console.WriteLine();
Console.WriteLine("=== 2. CLDR Plurals Across English, Polish, Arabic + Offset + Select + Ordinal ===");

int[] counts = [0, 1, 2, 3, 5, 11, 22, 100];

foreach (var count in counts)
{
   Console.WriteLine(
      $"count={count,3} | EN: {AppMessages.For(AppMessages.Locale.En).Cart.Items(count)} | PL: {AppMessages.For(AppMessages.Locale.Pl).Cart.Items(count)} | AR: {AppMessages.For(AppMessages.Locale.Ar).Cart.Items(count)}");
}

Console.WriteLine($"Offset plural (EN, 0): {AppMessages.For(AppMessages.Locale.En).Cart.SocialLikes(0, "Alice")}");
Console.WriteLine($"Offset plural (EN, 1): {AppMessages.For(AppMessages.Locale.En).Cart.SocialLikes(1, "Alice")}");
Console.WriteLine($"Offset plural (EN, 2): {AppMessages.For(AppMessages.Locale.En).Cart.SocialLikes(2, "Alice")}");
Console.WriteLine($"Offset plural (EN, 5): {AppMessages.For(AppMessages.Locale.En).Cart.SocialLikes(5, "Alice")}");
Console.WriteLine($"Nested Select+Plural (PL, female, 3): {AppMessages.For(AppMessages.Locale.Pl).Notifications.Inbox("female", 3)}");
Console.WriteLine($"Ordinal (EN): 1->{AppMessages.For(AppMessages.Locale.En).Cart.Rank(1)}, 2->{AppMessages.For(AppMessages.Locale.En).Cart.Rank(2)}, 3->{AppMessages.For(AppMessages.Locale.En).Cart.Rank(3)}, 11->{AppMessages.For(AppMessages.Locale.En).Cart.Rank(11)}, 21->{AppMessages.For(AppMessages.Locale.En).Cart.Rank(21)}");
Console.WriteLine($"Pseudo-locale (qps-ploc): {AppMessages.For(AppMessages.Locale.QpsPloc).Pages.Hero.Welcome("Marvin")}");

Console.WriteLine();
Console.WriteLine("=== 3. Compile-Time GNU Gettext PO Catalog (msgctxt + Polish plurals) ===");
Console.WriteLine($"PO EN greeting: {CliMessages.For(CliMessages.Locale.En).Cli.Greeting("Marvin")}");
Console.WriteLine($"PO PL files (1/3/5): {CliMessages.For(CliMessages.Locale.Pl).Cli.Files(1)} / {CliMessages.For(CliMessages.Locale.Pl).Cli.Files(3)} / {CliMessages.For(CliMessages.Locale.Pl).Cli.Files(5)}");

Console.WriteLine();
Console.WriteLine("=== 4. Ecosystem Adapters (Pipelines, Audit, Pages, AspNetCore) ===");
var services = new ServiceCollection();
services
   .AddBeskarLocalization(opts => opts.EnablePseudoLocalization = true)
   .AddCatalog(AppMessages.Instance)
   .AddCatalog(CliMessages.Instance)
   .UseInMemoryOverrides(overrides =>
   {
      overrides.TrySetOverride("en", AppMessages.Keys.PagesHeroWelcome, "Enterprise welcome, {userName}!", scopeId: "tenant-acme");
   })
   .AddAuditLocalization()
   .AddPagesLocalization(omitDefaultLocalePrefix: true, baseOrigin: "https://docs.beskar.dev")
   .AddAspNetCore();

services
   .AddBeskarPipelines()
   .UseBeskarLocalization();

using var provider = services.BuildServiceProvider(new ServiceProviderOptions
{
   ValidateScopes = true,
   ValidateOnBuild = true
});

var localizationFormatter = provider.GetRequiredService<ILocalizationFormatter>();
var pipelineLocalizer = provider.GetRequiredService<IPipelineLocalizer>();
Console.WriteLine($"Pipelines IPipelineLocalizer (PL): {pipelineLocalizer.GetString("pl", AppMessages.Keys.AuthErrorsForbidden)}");
Console.WriteLine($"Pipelines built-in fallback (DE): {pipelineLocalizer.GetString("de", "ratelimit.exceeded")}");
var pipelineError = LocalizedPipelineErrors.Forbidden(localizationFormatter, "de", "auth.forbidden", AppMessages.Keys.AuthErrorsForbidden);
Console.WriteLine($"Pipelines LocalizedPipelineError (DE): [{pipelineError.Kind}] {pipelineError.Code} - {pipelineError.Message}");

var auditFormatter = provider.GetRequiredService<LocalizedAuditRecordFormatter>();
var auditRecord = new AuditRecord
{
   Id = AuditRecordId.NewId(placedAt),
   OccurredAtUtc = placedAt,
   EventCode = "user.role_changed",
   EventVersion = 1,
   Category = "Security",
   Severity = AuditSeverity.Warning,
   ScopeId = "org-beskar",
   ActorId = "admin@beskar.dev",
   TargetId = "bob@beskar.dev",
   PayloadJson = """{"newRole":"Owner"}"""
};

Console.WriteLine($"Audit formatted (EN): {auditFormatter.FormatRecord(auditRecord, "en")}");
Console.WriteLine($"Audit formatted (DE): {auditFormatter.FormatRecord(auditRecord, "de")}");

var routeResolver = provider.GetRequiredService<LocalizedRouteResolver>();
var pageContext = routeResolver.CreatePageContext("/ar/docs/getting-started", localizationFormatter);
var pageBuf = new ArrayBufferWriter<byte>(512);
HtmlEscapedLocalizationWriter.WriteHtmlOpenTagUtf8(pageBuf, pageContext.Locale);
pageBuf.Write("\n"u8);
HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(pageBuf, pageContext.CanonicalUrl);
HtmlEscapedLocalizationWriter.WriteAlternateLinksUtf8(pageBuf, pageContext.AlternateLinks);
HtmlEscapedLocalizationWriter.WriteHtmlSafeUtf8(
   pageBuf,
   localizationFormatter,
   LocaleTag.Parse("en", CultureInfo.InvariantCulture),
   AppMessages.Keys.PagesHeroWelcome,
   [LocalizationArgument.String("userName", "<script>alert(1)</script>")]);
Console.WriteLine("Pages UTF-8 HTML output:");
Console.WriteLine(Encoding.UTF8.GetString(pageBuf.WrittenSpan));

var httpContext = new DefaultHttpContext();
httpContext.Request.Path = "/api/admin/settings";
httpContext.Response.Body = new MemoryStream();
httpContext.Items[typeof(ILocalizationContext)] = new LocalizationContext(LocaleTag.Parse("de", CultureInfo.InvariantCulture));
await LocalizedProblemDetailsWriter.WriteLocalizedProblemAsync(
   httpContext,
   localizationFormatter,
   AppMessages.Keys.ProblemForbiddenTitle,
   AppMessages.Keys.ProblemForbiddenDetail,
   [LocalizationArgument.String("userName", "alice@beskar.dev")],
   statusCode: StatusCodes.Status403Forbidden);

httpContext.Response.Body.Position = 0;
using var reader = new StreamReader(httpContext.Response.Body, Encoding.UTF8);
Console.WriteLine($"AspNetCore RFC 9457 JSON (DE): {await reader.ReadToEndAsync()}");

Console.WriteLine();
Console.WriteLine($"Tenant override ('tenant-acme'): {localizationFormatter.Format("en", AppMessages.Keys.PagesHeroWelcome, [LocalizationArgument.String("userName", "Ada")], scopeId: "tenant-acme")}");
Console.WriteLine($"Coverage complete: {AppMessages.Instance.GetCoverageReport().IsComplete} ({AppMessages.Instance.GetCoverageReport().TotalKeys} keys x {AppMessages.Instance.SupportedLocales.Count} locales)");
