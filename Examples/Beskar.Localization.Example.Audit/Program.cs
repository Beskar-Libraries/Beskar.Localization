using System.Globalization;
using System.Text;
using Beskar.Audit.Contracts.Delegates;
using Beskar.Audit.Contracts.Enums;
using Beskar.Audit.Contracts.Interfaces;
using Beskar.Audit.Contracts.Models;
using Beskar.Audit.DependencyInjection;
using Beskar.Audit.Export;
using Beskar.Audit.Generated;
using Beskar.Audit.Sinks.DependencyInjection;
using Beskar.Localization.Audit;
using Beskar.Localization.DependencyInjection;
using Beskar.Localization.Example.Audit;
using Microsoft.Extensions.DependencyInjection;

Console.OutputEncoding = Encoding.UTF8;

var services = new ServiceCollection();

services
   .AddBeskarLocalization()
   .AddCatalog(AuditMessages.Instance)
   .UseInMemoryOverrides(overrides =>
   {
      overrides.TrySetOverride(
         "en",
         AuditMessages.Keys.AuditTeamRolePromoted,
         "[ACME Compliance] {actor} granted elevated role \"{newRole}\" to {target} (workspace={scope}).",
         scopeId: "workspace-acme");
   });

services.AddSingleton<IAuditEventCatalog>(AuditEventCatalog.Instance);

services
   .AddBeskarAudit(options =>
   {
      options.DefaultLanguage = "en";
      options.HashChainMode = AuditHashChainMode.InRecorder;
   })
   .AddInMemorySink(registerAsReader: true)
   .UseBeskarLocalization();

await using var provider = services.BuildServiceProvider(new ServiceProviderOptions
{
   ValidateScopes = true,
   ValidateOnBuild = true
});

var recorder = provider.GetRequiredService<IAuditRecorder>();
var reader = provider.GetRequiredService<IAuditReader>();
var templateOverrides = provider.GetRequiredService<IAuditTemplateOverrideProvider>();
var localizedFormatter = provider.GetRequiredService<AuditRecordLocalizedFormatter>();

Console.WriteLine("=== 1. Cross-Catalog Audit Translation Coverage ===");

string[] languages = ["en", "de", "pl", "ar"];

foreach (var lang in languages)
{
   var coverage = AuditLocalizationCoverageBridge.ComputeCoverage(
      AuditEventCatalog.Instance,
      AuditMessages.Instance,
      lang);

   Console.WriteLine(string.Create(
      CultureInfo.InvariantCulture,
      $"  [{coverage.Language,-2}] {coverage.TranslatedEvents}/{coverage.TotalEvents} events translated ({coverage.CoveragePercent:F0}%) | complete={coverage.IsComplete}"));
}

Console.WriteLine();
Console.WriteLine("=== 2. Record Tamper-Evident Audit Events ===");

await recorder.ForWorkspace("workspace-eu").RolePromotedAsync(
   actorId: "admin@beskar.dev",
   memberId: "ada@beskar.dev",
   newRole: "SecurityLead");

await recorder.ForWorkspace("workspace-eu").OrderRefundedAsync(
   actorId: "billing@beskar.dev",
   orderId: "ORD-2026-42",
   amount: 149.95m,
   currency: "EUR",
   itemCount: 3);

await recorder.ForWorkspace("workspace-acme").RolePromotedAsync(
   actorId: "ciso@acme.example",
   memberId: "bob@acme.example",
   newRole: "Owner");

Console.WriteLine("  Recorded 3 SHA-256 hash-chained audit events across workspace-eu and workspace-acme.");

Console.WriteLine();
Console.WriteLine("=== 3. Re-Render Persisted Records in EN / DE / PL / AR (+ Tenant Override) ===");

var records = new List<AuditRecord>();

await foreach (var record in reader.QueryAsync(new AuditQuery { SortDirection = AuditSortDirection.Ascending }))
{
   records.Add(record);
}

foreach (var record in records)
{
   Console.WriteLine($"  Event={record.EventCode} | Scope={record.ScopeId} | Seq={record.ScopeSequence.Value.ToString(CultureInfo.InvariantCulture)}");

   foreach (var lang in languages)
   {
      Console.WriteLine($"    [{lang}] {localizedFormatter(record, lang)}");
   }
}

Console.WriteLine();
Console.WriteLine("=== 4. IAuditTemplateOverrideProvider & Localized CSV Export ===");
Console.WriteLine($"  Template override (de, billing.order.refunded): {templateOverrides.TryGetTemplate("billing.order.refunded", "de")}");

using var csvStream = new MemoryStream();
await AuditExporter.ExportAsync(
   reader.QueryAsync(new AuditQuery { SortDirection = AuditSortDirection.Ascending }),
   csvStream,
   new AuditExportOptions
   {
      Format = AuditExportFormat.Csv,
      MessageFormatter = record => localizedFormatter(record, "de")
   });

var csvLines = Encoding.UTF8.GetString(csvStream.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
Console.WriteLine($"  Exported {(csvLines.Length - 1).ToString(CultureInfo.InvariantCulture)} localized German CSV rows:");

for (var i = 1; i < csvLines.Length; i++)
{
   Console.WriteLine($"    Row {i.ToString(CultureInfo.InvariantCulture)}: {csvLines[i].TrimEnd('\r')}");
}
