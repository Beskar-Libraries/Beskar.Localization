using Beskar.Audit.Contracts.Delegates;
using Beskar.Audit.Contracts.Enums;
using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;
using Beskar.Audit.Contracts.Primitives;
using Beskar.Localization.Adapters.Tests.Fixtures;
using Beskar.Localization.Audit;
using Beskar.Localization.Contracts.Interfaces;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Parsers;
using Beskar.Localization.Runtime;
using Microsoft.Extensions.DependencyInjection;

namespace Beskar.Localization.Adapters.Tests;

public sealed class AuditAdapterExhaustiveTests
{
   [Test]
   public async Task ValidatesNullAndWhitespaceGuardsAcrossAuditAdapter()
   {
      var registry = new CompositeLocalizationCatalogRegistry([AdapterCatalog.Instance]);
      var formatter = new DefaultLocalizationFormatter(registry);
      var auditCatalog = new StubAuditEventCatalog([]);
      var recordFormatter = new LocalizedAuditRecordFormatter(formatter, registry);

      await Assert.That(() => ((IAuditBuilder)null!).UseBeskarLocalization()).Throws<ArgumentNullException>();
      await Assert.That(() => ((ILocalizationBuilder)null!).AddAuditLocalization()).Throws<ArgumentNullException>();
      await Assert.That(() => new CatalogAuditTemplateOverrideProvider(null!)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizedAuditRecordFormatter(null!, registry)).Throws<ArgumentNullException>();
      await Assert.That(() => new LocalizedAuditRecordFormatter(formatter, null!)).Throws<ArgumentNullException>();
      await Assert.That(() => recordFormatter.FormatRecord(null!, "en")).Throws<ArgumentNullException>();

      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(null!, AdapterCatalog.Instance, "en")).Throws<ArgumentNullException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, (ILocalizationCatalog)null!, "en")).Throws<ArgumentNullException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, AdapterCatalog.Instance, "")).Throws<ArgumentException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, AdapterCatalog.Instance, "   ")).Throws<ArgumentException>();

      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(null!, registry, "en")).Throws<ArgumentNullException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, (ILocalizationCatalogRegistry)null!, "en")).Throws<ArgumentNullException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, registry, "")).Throws<ArgumentException>();
      await Assert.That(() => AuditLocalizationCoverageBridge.ComputeCoverage(auditCatalog, registry, "   ")).Throws<ArgumentException>();
   }

   [Test]
   [Arguments("audit.", "audit.ev.one")]
   [Arguments("events.", "events.ev.one")]
   [Arguments("", "ev.one")]
   public async Task RegistersAuditServicesViaLocalizationBuilderWithCustomPrefixes(string keyPrefix, string catalogKey)
   {
      var customCatalog = RuntimeLocalizationCatalog.FromStrings(
         "CustomAudit",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string> { [catalogKey] = "Rendered {actor}" }
         });

      var services = new ServiceCollection();
      services
         .AddBeskarLocalization()
         .AddCatalog(customCatalog)
         .AddAuditLocalization(keyPrefix);

      using var sp = services.BuildServiceProvider(new ServiceProviderOptions
      {
         ValidateScopes = true,
         ValidateOnBuild = true
      });

      var overrideProvider = sp.GetRequiredService<IAuditTemplateOverrideProvider>();
      var recordFormatter = sp.GetRequiredService<LocalizedAuditRecordFormatter>();
      var del = sp.GetRequiredService<AuditRecordLocalizedFormatter>();

      var ts = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
      var record = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "ev.one",
         EventVersion = 1,
         Category = "Sec",
         Severity = AuditSeverity.Info,
         ActorId = "ada"
      };

      await Assert.That(overrideProvider.TryGetTemplate("ev.one", "en")).IsEqualTo("Rendered {actor}");
      await Assert.That(recordFormatter.FormatRecord(record, "en")).IsEqualTo("Rendered ada");
      await Assert.That(del(record, "en")).IsEqualTo("Rendered ada");
   }

   [Test]
   public async Task ComputesAuditCoverageAcrossEmptyUnsupportedChildMultiCatalogUnprefixedAndLongKeys()
   {
      var longEventCode = "event." + new string('x', 140);
      var catA = RuntimeLocalizationCatalog.FromStrings(
         "CatA",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string>
            {
               ["audit.ev.prefixed"] = "Prefixed EN",
               ["audit." + longEventCode] = "Long EN"
            },
            ["de"] = new Dictionary<string, string>
            {
               ["audit.ev.prefixed"] = "Prefixed DE",
               ["audit." + longEventCode] = "Long DE"
            }
         });

      var catB = RuntimeLocalizationCatalog.FromStrings(
         "CatB",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string> { ["ev.direct"] = "Direct EN" },
            ["de"] = new Dictionary<string, string> { ["ev.direct"] = "Direct DE" }
         });

      var emptyAudit = new StubAuditEventCatalog([]);
      var multiAudit = new StubAuditEventCatalog([
         new AuditEventDescriptor("ev.prefixed", 1, "C", AuditSeverity.Info, null, null, false, false, []),
         new AuditEventDescriptor("ev.direct", 1, "C", AuditSeverity.Info, null, null, false, false, []),
         new AuditEventDescriptor(longEventCode, 1, "C", AuditSeverity.Info, null, null, false, false, []),
         new AuditEventDescriptor("ev.missing", 1, "C", AuditSeverity.Warning, null, null, false, false, [])
      ]);

      var registry = new CompositeLocalizationCatalogRegistry([catA, catB]);

      var emptyCov = AuditLocalizationCoverageBridge.ComputeCoverage(emptyAudit, catA, "en");
      var unsupportedLocaleCov = AuditLocalizationCoverageBridge.ComputeCoverage(multiAudit, catA, "fr");
      var childLocaleCov = AuditLocalizationCoverageBridge.ComputeCoverage(multiAudit, catA, "de-AT");
      var multiRegCov = AuditLocalizationCoverageBridge.ComputeCoverage(multiAudit, registry, "de");
      var nullPrefixCov = AuditLocalizationCoverageBridge.ComputeCoverage(multiAudit, catB, "de", keyPrefix: null!);

      await Assert.That(emptyCov.TotalEvents).IsEqualTo(0);
      await Assert.That(emptyCov.IsComplete).IsTrue();

      await Assert.That(unsupportedLocaleCov.TranslatedEvents).IsEqualTo(0);
      await Assert.That(unsupportedLocaleCov.MissingEventCodes.Count).IsEqualTo(4);

      await Assert.That(childLocaleCov.TranslatedEvents).IsEqualTo(0);
      await Assert.That(childLocaleCov.MissingEventCodes.Count).IsEqualTo(4);

      await Assert.That(multiRegCov.TotalEvents).IsEqualTo(4);
      await Assert.That(multiRegCov.TranslatedEvents).IsEqualTo(3);
      await Assert.That(multiRegCov.MissingEventCodes.Count).IsEqualTo(1);
      await Assert.That(multiRegCov.MissingEventCodes).Contains("ev.missing");

      await Assert.That(nullPrefixCov.TranslatedEvents).IsEqualTo(1);
   }

   [Test]
   public async Task ExercisesCatalogAuditTemplateOverrideProviderEdgeCasesAndPrecedence()
   {
      var longEventCode = "long." + new string('z', 140);
      var catalog = RuntimeLocalizationCatalog.FromStrings(
         "AuditCat",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string>
            {
               ["audit.ev.one"] = "Catalog prefixed",
               ["ev.unprefixed"] = "Catalog unprefixed",
               ["audit." + longEventCode] = "Catalog long"
            }
         });

      var overrides = new InMemoryLocalizationOverrideProvider();
      overrides.TrySetOverride("en", "audit.ev.one", "Override prefixed");

      var registry = new CompositeLocalizationCatalogRegistry([catalog]);
      var withOverrides = new CatalogAuditTemplateOverrideProvider(registry, overrides);
      var withoutOverrides = new CatalogAuditTemplateOverrideProvider(registry, overrideProvider: null, keyPrefix: null!);

      await Assert.That(withOverrides.TryGetTemplate("", "en")).IsNull();
      await Assert.That(withOverrides.TryGetTemplate("   ", "en")).IsNull();
      await Assert.That(withOverrides.TryGetTemplate("unknown.ev", "en")).IsNull();
      await Assert.That(withOverrides.TryGetTemplate("ev.one", "en")).IsEqualTo("Override prefixed");
      await Assert.That(withOverrides.TryGetTemplate("ev.one", null!)).IsEqualTo("Catalog prefixed");
      await Assert.That(withOverrides.TryGetTemplate("ev.unprefixed", "en")).IsEqualTo("Catalog unprefixed");
      await Assert.That(withOverrides.TryGetTemplate(longEventCode, "en")).IsEqualTo("Catalog long");
      await Assert.That(withoutOverrides.TryGetTemplate("ev.unprefixed", "en")).IsEqualTo("Catalog unprefixed");
      await Assert.That(withoutOverrides.TryGetTemplate("ev.one", "en")).IsNull();
   }

   [Test]
   public async Task ExtractsAllJsonPayloadTypesMetadataFieldsHandlesLongKeysAndSkipsUpcastWhenNotNeeded()
   {
      var longEventCode = "evt." + new string('a', 140);
      var catalog = RuntimeLocalizationCatalog.FromStrings(
         "RichAudit",
         "en",
         new Dictionary<string, IReadOnlyDictionary<string, string>>
         {
            ["en"] = new Dictionary<string, string>
            {
               ["audit.rich"] = "{eventCode}|{category}|{severity}|{actor}|{target}|{scope}|{scopeType}|{s}|{i}|{m:F2}|{d:E1}|{bt}|{bf}|{extraVal}",
               ["direct.ev"] = "Direct {eventCode}",
               ["audit." + longEventCode] = "Long {eventCode}"
            }
         });

      var auditCatalog = new StubAuditEventCatalog([
         new AuditEventDescriptor("rich", 2, "Sec", AuditSeverity.Warning, null, null, false, false, [])
      ]);

      var registry = new CompositeLocalizationCatalogRegistry([catalog]);
      var formatter = new DefaultLocalizationFormatter(registry);
      var withCatalog = new LocalizedAuditRecordFormatter(formatter, registry, "audit.", auditCatalog);
      var noCatalog = new LocalizedAuditRecordFormatter(formatter, registry, "audit.", auditCatalog: null);
      var upcaster = new StubAuditUpcasterPipeline("{\"s\":\"upcasted\"}");

      var ts = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
      var v2Record = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "rich",
         EventVersion = 2,
         Category = "Sec",
         Severity = AuditSeverity.Warning,
         ActorId = "ada",
         TargetId = "order-1",
         ScopeId = "tenant-9",
         ScopeType = "Tenant",
         PayloadJson = "{\"s\":\"txt\",\"i\":42,\"m\":12.5,\"d\":1e30,\"bt\":true,\"bf\":false,\"n\":null,\"obj\":{\"k\":1},\"arr\":[1,2]}",
         ExtraJson = "{\"extraVal\":\"ex\"}"
      };

      var v3Record = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "rich",
         EventVersion = 3,
         Category = "Sec",
         Severity = AuditSeverity.Info,
         PayloadJson = "[1,2,3]",
         ExtraJson = "\"not-an-object\""
      };

      var renderedRich = withCatalog.FormatRecord(v2Record, language: null, upcasters: upcaster);
      var renderedNoCat = noCatalog.FormatRecord(v2Record, language: "   ", upcasters: upcaster);
      var renderedV3 = withCatalog.FormatRecord(v3Record, language: "en", upcasters: upcaster);

      await Assert.That(upcaster.UpcastCallCount).IsEqualTo(0);
      await Assert.That(renderedRich).IsEqualTo("rich|Sec|Warning|ada|order-1|tenant-9|Tenant|txt|42|12.50|1.0E+030|true|false|ex");
      await Assert.That(renderedNoCat).IsEqualTo(renderedRich);
      await Assert.That(renderedV3).Contains("rich|Sec|Info");

      var emptyCodeRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "   ",
         EventVersion = 1,
         Category = "Sec",
         Severity = AuditSeverity.Info,
         Message = "raw-msg"
      };

      var nullMsgUnknown = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "unknown.ev",
         EventVersion = 1,
         Category = "Sec",
         Severity = AuditSeverity.Info,
         Message = null
      };

      var directRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = "direct.ev",
         EventVersion = 1,
         Category = "Sec",
         Severity = AuditSeverity.Info
      };

      var longRecord = new AuditRecord
      {
         Id = AuditRecordId.NewId(ts),
         OccurredAtUtc = ts,
         EventCode = longEventCode,
         EventVersion = 1,
         Category = "Sec",
         Severity = AuditSeverity.Info
      };

      await Assert.That(withCatalog.FormatRecord(emptyCodeRecord, "en")).IsEqualTo("raw-msg");
      await Assert.That(withCatalog.FormatRecord(nullMsgUnknown, "en", upcasters: upcaster)).IsNull();
      await Assert.That(upcaster.UpcastCallCount).IsEqualTo(0);
      await Assert.That(withCatalog.FormatRecord(directRecord, "en")).IsEqualTo("Direct direct.ev");
      await Assert.That(withCatalog.FormatRecord(longRecord, "en")).IsEqualTo("Long " + longEventCode);
   }
}
