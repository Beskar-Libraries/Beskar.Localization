using Beskar.Audit.Contracts.Delegates;
using Beskar.Audit.Contracts.Enums;
using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;
using Beskar.Audit.Contracts.Primitives;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.Audit;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Pipelines;
using Beskar.Pipelines.Contracts.Enums;
using Beskar.Pipelines.Contracts.Interfaces;
using Beskar.Pipelines.Contracts.Models;
using Beskar.Pipelines.DependencyInjection;
using Beskar.Pipelines.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests;

public sealed class PipelinesAndAuditAdapterTests
{
   [Test]
   public async Task WiresCatalogIntoPipelinesLocalizerLanguageOptionsOverridesAndErrorFactories()
   {
      var services = new ServiceCollection();
      services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance)
         .UseInMemoryOverrides(o => o.TrySetOverride("de", "auth.unauthorized", "Eigene Anmeldung erforderlich."));

      services
         .AddBeskarPipelines()
         .UseBeskarLocalization();

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var pipelineLocalizer = sp.GetRequiredService<IPipelineLocalizer>();
      var langOptions = sp.GetRequiredService<LanguageOptions>();
      var formatter = sp.GetRequiredService<ILocalizationFormatter>();

      await Assert.That(pipelineLocalizer.GetString("de", AdapterCatalog.Keys.AuthForbidden)).IsEqualTo("Zugriff verweigert.");
      await Assert.That(pipelineLocalizer.GetString("ar", AdapterCatalog.Keys.AuthForbidden)).IsEqualTo("تم رفض الوصول.");
      await Assert.That(pipelineLocalizer.GetString("de", "auth.unauthorized")).IsEqualTo("Eigene Anmeldung erforderlich.");
      await Assert.That(pipelineLocalizer.GetString("de", "ratelimit.exceeded")).Contains("Zu viele Anfragen");
      await Assert.That(langOptions.SupportedLanguages).Contains("ar");
      await Assert.That(langOptions.SupportedLanguages.Any(static l => l.Equals("qps-ploc", StringComparison.OrdinalIgnoreCase))).IsFalse();
      await Assert.That(langOptions.DefaultLanguage).IsEqualTo("en");

      var forbidden = LocalizedPipelineErrors.Forbidden(formatter, "de", "AUTH_FORBIDDEN", AdapterCatalog.Keys.AuthForbidden);
      var unavailable = LocalizedPipelineErrors.Unavailable(formatter, "de", "SVC_DOWN", AdapterCatalog.Keys.AuthForbidden, retryAfterSeconds: 30);
      var unexpected = LocalizedPipelineErrors.Unexpected(formatter, "en", "ERR_UNEXPECTED", AdapterCatalog.Keys.AuthForbidden);

      await Assert.That(forbidden.Kind).IsEqualTo(PipelineErrorKind.Forbidden);
      await Assert.That(forbidden.Message).IsEqualTo("Zugriff verweigert.");
      await Assert.That(unavailable.Kind).IsEqualTo(PipelineErrorKind.Unavailable);
      await Assert.That(unavailable.RetryAfterSeconds).IsEqualTo(30);
      await Assert.That(unexpected.Kind).IsEqualTo(PipelineErrorKind.Unexpected);

      var pipelineCtx = new PipelineContext { Language = "de-AT" };
      var tag = pipelineCtx.GetLocaleTag();
      var locCtx = pipelineCtx.ToLocalizationContext("tenant-1");

      await Assert.That(tag.Canonical).IsEqualTo("de-AT");
      await Assert.That(locCtx.Locale.Canonical).IsEqualTo("de-AT");
      await Assert.That(locCtx.ScopeId).IsEqualTo("tenant-1");
   }

   [Test]
   public async Task HonorsDisabledBuiltInFallbackInCatalogPipelineLocalizer()
   {
      var services = new ServiceCollection();
      services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance);

      services
         .AddBeskarPipelines()
         .UseBeskarLocalization(fallbackToBuiltInMessages: false, includePseudoLocales: true);

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var pipelineLocalizer = sp.GetRequiredService<IPipelineLocalizer>();
      var langOptions = sp.GetRequiredService<LanguageOptions>();

      await Assert.That(pipelineLocalizer.GetString("de", "ratelimit.exceeded")).IsEqualTo("ratelimit.exceeded");
      await Assert.That(langOptions.SupportedLanguages).Contains("qps-Ploc");
   }

   [Test]
   public async Task FormatsAuditRecordsWithUpcastingResolvesOverridesAndComputesCoverage()
   {
      var stubAuditCatalog = new StubAuditEventCatalog([
         new AuditEventDescriptor("order.created", 2, "Commerce", AuditSeverity.Info, null, null, false, false, ["orderId", "amount"]),
         new AuditEventDescriptor("order.deleted", 1, "Commerce", AuditSeverity.Warning, null, null, false, false, ["orderId"])
      ]);

      var services = new ServiceCollection();
      services.AddSingleton<IAuditEventCatalog>(stubAuditCatalog);
      services
         .AddBeskarLocalization()
         .AddCatalog(AdapterCatalog.Instance)
         .UseInMemoryOverrides(o => o.TrySetOverride("en", "custom.unprefixed", "Unprefixed override {actor}"));

      new StubAuditBuilder(services).UseBeskarLocalization();

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var overrideProvider = sp.GetRequiredService<IAuditTemplateOverrideProvider>();
      var formatterDelegate = sp.GetRequiredService<AuditRecordLocalizedFormatter>();
      var registry = sp.GetRequiredService<ILocalizationCatalogRegistry>();

      var deTemplate = overrideProvider.TryGetTemplate("order.created", "de");
      var unprefixedTemplate = overrideProvider.TryGetTemplate("custom.unprefixed", "en");

      await Assert.That(deTemplate).IsEqualTo("{actor} erstellte Bestellung {orderId} über {amount:decimal:N2}.");
      await Assert.That(unprefixedTemplate).IsEqualTo("Unprefixed override {actor}");

      var ts = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
      var legacyV1Record = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "order.created",
         EventVersion = 1,
         Category = "Commerce",
         Severity = AuditSeverity.Info,
         ActorId = "ada@beskar.dev",
         PayloadJson = """{"legacyId":"OLD-1"}"""
      };

      var upcaster = new StubAuditUpcasterPipeline("""{"orderId":"ORD-99","amount":49.5}""");
      var enRendered = formatterDelegate(legacyV1Record, "en", upcasters: upcaster);
      var deRendered = formatterDelegate(legacyV1Record, "de", upcasters: upcaster);

      await Assert.That(upcaster.UpcastCallCount).IsEqualTo(2);
      await Assert.That(enRendered).IsEqualTo("ada@beskar.dev created order ORD-99 for 49.50.");
      await Assert.That(deRendered).IsEqualTo("ada@beskar.dev erstellte Bestellung ORD-99 über 49,50.");

      var overrideRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "custom.unprefixed",
         EventVersion = 1,
         Category = "Custom",
         Severity = AuditSeverity.Info,
         ActorId = "marvin@beskar.dev"
      };

      await Assert.That(formatterDelegate(overrideRecord, "en")).IsEqualTo("Unprefixed override marvin@beskar.dev");

      var catalogCoverage = AuditLocalizationCoverageBridge.ComputeCoverage(stubAuditCatalog, AdapterCatalog.Instance, "de");
      var registryCoverage = AuditLocalizationCoverageBridge.ComputeCoverage(stubAuditCatalog, registry, "de");

      await Assert.That(catalogCoverage.TotalEvents).IsEqualTo(2);
      await Assert.That(catalogCoverage.TranslatedEvents).IsEqualTo(1);
      await Assert.That(catalogCoverage.IsComplete).IsFalse();
      await Assert.That(catalogCoverage.MissingEventCodes).Contains("order.deleted");
      await Assert.That(registryCoverage.TranslatedEvents).IsEqualTo(1);
   }
}
