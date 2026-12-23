using System.Buffers;
using System.Globalization;
using System.Net;
using System.Text;
using Beskar.Audit.Contracts.Enums;
using Beskar.Audit.Contracts.Models;
using Beskar.Audit.Contracts.Primitives;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.AspNetCore;
using Beskar.Localization.Audit;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.Contracts.Models;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Pages;
using Beskar.Localization.Parsers;
using Beskar.Localization.Pipelines;
using Beskar.Localization.Runtime;
using Beskar.Localization.Telemetry;
using Beskar.Pipelines.Contracts.Enums;
using Beskar.Pipelines.Contracts.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests;

public sealed class AdapterEdgeCasesTests
{
   [Test]
   public async Task RejectsTrailingControlCharsInLocalizedRouteResolverAndEscapesAttributes()
   {
      LocaleTag[] locales =
      [
         LocaleTag.Parse("en", CultureInfo.InvariantCulture),
         LocaleTag.Parse("de", CultureInfo.InvariantCulture),
         LocaleTag.Parse("qps-ploc", CultureInfo.InvariantCulture)
      ];

      var resolver = new LocalizedRouteResolver(locales, locales[0], omitDefaultLocalePrefix: false, baseOrigin: "https://beskar.dev/");

      await Assert.That(() => resolver.ParsePath("/de/docs\r\n")).Throws<ArgumentException>();
      await Assert.That(() => resolver.ParsePath("\n/de/docs")).Throws<ArgumentException>();
      await Assert.That(() => resolver.BuildLocalizedUrl(locales[1], "/docs\r\n")).Throws<ArgumentException>();

      var rootDe = resolver.ParsePath("/de/");
      var exactDe = resolver.ParsePath("/de");
      var doubleSlash = resolver.ParsePath("//de/docs");

      await Assert.That(rootDe.Locale.Canonical).IsEqualTo("de");
      await Assert.That(rootDe.LogicalPath).IsEqualTo("/");
      await Assert.That(exactDe.LogicalPath).IsEqualTo("/");
      await Assert.That(doubleSlash.HadExplicitLocalePrefix).IsFalse();
      await Assert.That(resolver.BuildLocalizedUrl(locales[0], "/docs", includeOrigin: true)).IsEqualTo("https://beskar.dev/en/docs");

      var linksWithPseudo = resolver.BuildAlternateLinks("/docs", includeOrigin: true, excludePseudoLocales: false);
      await Assert.That(linksWithPseudo.Any(static l => l.HrefLang.Equals("qps-Ploc", StringComparison.OrdinalIgnoreCase))).IsTrue();

      var utf8 = new ArrayBufferWriter<byte>(256);
      HtmlEscapedLocalizationWriter.WriteCanonicalLinkUtf8(utf8, "https://beskar.dev/?a=1&b=\"x\"\n");
      var rendered = Encoding.UTF8.GetString(utf8.WrittenSpan);

      await Assert.That(rendered).Contains("&amp;b=&quot;x&quot;&#10;");
   }

   [Test]
   public async Task ShieldsThrowingScopeResolverPreservesVaryHeaderAndComposesAspNetCoreOptions()
   {
      var builder = WebApplication.CreateBuilder();
      builder.WebHost.UseTestServer();
      builder.Services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance)
         .AddAspNetCore(o =>
         {
            o.AllowPseudoLocales = true;
            o.ScopeIdResolver = static _ => throw new InvalidOperationException("Boom");
         })
         .AddAspNetCore();

      await using var app = builder.Build();
      app.Use(async (ctx, next) =>
      {
         ctx.Response.Headers.Vary = "Accept-Encoding";
         await next();
      });
      app.UseBeskarLocalization();
      app.Run(async ctx =>
      {
         await ctx.Response.WriteAsync($"{ctx.GetLocale().Canonical}|{ctx.GetLocalizationContext()?.ScopeId ?? "null"}");
      });

      await app.StartAsync();
      using var client = app.GetTestClient();

      var res = await client.GetAsync("/?lang=qps-ploc");
      var body = await res.Content.ReadAsStringAsync();

      await Assert.That(res.StatusCode).IsEqualTo(HttpStatusCode.OK);
      await Assert.That(body).IsEqualTo("qps-Ploc|null");
      await Assert.That(res.Headers.Vary).Contains("Accept-Encoding");
      await Assert.That(res.Headers.Vary).Contains("Accept-Language");

      var evilReq = new HttpRequestMessage(HttpMethod.Get, "/?lang=de%0D%0AX-Evil:1");
      var evilRes = await client.SendAsync(evilReq);
      var evilBody = await evilRes.Content.ReadAsStringAsync();
      await Assert.That(evilBody).IsEqualTo("en|null");
   }

   [Test]
   public async Task DetectsMissingTranslationsInPartialCatalogsInsideAuditCoverageBridge()
   {
      var partialCatalog = RuntimeLocalizationCatalog.FromStrings(
         "PartialAudit",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string>
            {
               ["audit.order.created"] = "Created {orderId}",
               ["audit.order.deleted"] = "Deleted {orderId}"
            },
            ["de"] = new Dictionary<string, string>
            {
               ["audit.order.created"] = "Erstellt {orderId}"
            }
         });

      var stubAuditCatalog = new StubAuditEventCatalog([
         new AuditEventDescriptor("order.created", 1, "Commerce", AuditSeverity.Info, null, null, false, false, ["orderId"]),
         new AuditEventDescriptor("order.deleted", 1, "Commerce", AuditSeverity.Warning, null, null, false, false, ["orderId"])
      ]);

      var registry = new CompositeLocalizationCatalogRegistry([partialCatalog]);
      var directCoverage = AuditLocalizationCoverageBridge.ComputeCoverage(stubAuditCatalog, partialCatalog, "de");
      var registryCoverage = AuditLocalizationCoverageBridge.ComputeCoverage(stubAuditCatalog, registry, "de");
      var enCoverage = AuditLocalizationCoverageBridge.ComputeCoverage(stubAuditCatalog, partialCatalog, "en");

      await Assert.That(enCoverage.IsComplete).IsTrue();
      await Assert.That(directCoverage.TranslatedEvents).IsEqualTo(1);
      await Assert.That(directCoverage.MissingEventCodes).Contains("order.deleted");
      await Assert.That(registryCoverage.TranslatedEvents).IsEqualTo(1);
      await Assert.That(registryCoverage.MissingEventCodes).Contains("order.deleted");
   }

   [Test]
   public async Task HandlesAuditFormatterEdgeCasesIncludingMalformedPayloadExtraFieldsAndTenantScope()
   {
      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("en", "audit.order.created", "Tenant {scope}: {orderId} ({tag})", scopeId: "acme");

      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, overrideProvider: overrides);
      var auditFormatter = new LocalizedAuditRecordFormatter(formatter, registry);

      var ts = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
      var malformedRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "order.created",
         EventVersion = 1,
         Category = "Commerce",
         Severity = AuditSeverity.Info,
         ScopeId = "acme",
         Message = "fallback-msg",
         PayloadJson = "{not-valid-json",
         ExtraJson = """{"orderId":"O-7","tag":"vip"}"""
      };

      var rendered = auditFormatter.FormatRecord(malformedRecord, "en");
      await Assert.That(rendered).IsEqualTo("Tenant acme: O-7 (vip)");

      var unknownRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "unknown.event",
         EventVersion = 1,
         Category = "Commerce",
         Severity = AuditSeverity.Info,
         Message = "raw-fallback"
      };

      await Assert.That(auditFormatter.FormatRecord(unknownRecord, "en")).IsEqualTo("raw-fallback");
   }

   [Test]
   public async Task SupportsAllEightLocalizedPipelineErrorsWithScopesAndSingleMissingMetricIncrement()
   {
      var metrics = new LocalizationMetrics();
      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("en", AdapterCatalog.Keys.AuthForbidden, "Tenant forbidden", scopeId: "t1");

      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry, overrideProvider: overrides, metrics: metrics);
      var localizer = new CatalogPipelineLocalizer(formatter, registry, fallback: null);

      var missing = localizer.GetString("en", "no.such.key");
      await Assert.That(missing).IsEqualTo("no.such.key");
      await Assert.That(metrics.MissingKeyCount).IsEqualTo(1);
      await Assert.That(localizer.GetString("en", string.Empty)).IsEqualTo(string.Empty);

      var e1 = LocalizedPipelineErrors.Validation(formatter, "en", "C1", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");
      var e2 = LocalizedPipelineErrors.Unauthorized(formatter, "en", "C2", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");
      var e3 = LocalizedPipelineErrors.Forbidden(formatter, "en", "C3", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");
      var e4 = LocalizedPipelineErrors.NotFound(formatter, "en", "C4", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");
      var e5 = LocalizedPipelineErrors.Conflict(formatter, "en", "C5", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");
      var e6 = LocalizedPipelineErrors.RateLimited(formatter, "en", "C6", AdapterCatalog.Keys.AuthForbidden, 15, scopeId: "t1");
      var e7 = LocalizedPipelineErrors.Unavailable(formatter, "en", "C7", AdapterCatalog.Keys.AuthForbidden, 30, scopeId: "t1");
      var e8 = LocalizedPipelineErrors.Unexpected(formatter, "en", "C8", AdapterCatalog.Keys.AuthForbidden, scopeId: "t1");

      await Assert.That(e1.Kind).IsEqualTo(PipelineErrorKind.Validation);
      await Assert.That(e2.Kind).IsEqualTo(PipelineErrorKind.Unauthorized);
      await Assert.That(e3.Kind).IsEqualTo(PipelineErrorKind.Forbidden);
      await Assert.That(e4.Kind).IsEqualTo(PipelineErrorKind.NotFound);
      await Assert.That(e5.Kind).IsEqualTo(PipelineErrorKind.Conflict);
      await Assert.That(e6.Kind).IsEqualTo(PipelineErrorKind.RateLimited);
      await Assert.That(e6.RetryAfterSeconds).IsEqualTo(15);
      await Assert.That(e7.Kind).IsEqualTo(PipelineErrorKind.Unavailable);
      await Assert.That(e7.RetryAfterSeconds).IsEqualTo(30);
      await Assert.That(e8.Kind).IsEqualTo(PipelineErrorKind.Unexpected);
      await Assert.That(e1.Message).IsEqualTo("Tenant forbidden");

      var badLangCtx = new PipelineContext { Language = "invalid\r\n" };
      await Assert.That(badLangCtx.GetLocaleTag()).IsEqualTo(LocaleTag.English);
   }
}
