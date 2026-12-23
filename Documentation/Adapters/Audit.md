# Audit Adapter (`Beskar.Localization.Audit`)

`Beskar.Localization.Audit` connects compile-time catalogs and tenant overrides to `Beskar.Audit.Contracts` without taking a runtime dependency on the full `Beskar.Audit` implementation package.

## Registration

Wire from either `ILocalizationBuilder` or `IAuditBuilder`:

```csharp
services
   .AddBeskarLocalization()
   .AddCatalog(AppMessages.Instance)
   .AddAuditLocalization(keyPrefix: "audit.");
```

Or symmetrically on `IAuditBuilder`:

```csharp
services
   .AddBeskarAudit()
   .UseBeskarLocalization(keyPrefix: "audit.");
```

Both register:
- `IAuditTemplateOverrideProvider` (`CatalogAuditTemplateOverrideProvider`)
- `LocalizedAuditRecordFormatter`
- `AuditRecordLocalizedFormatter` delegate

## Template Overrides & Record Formatting

`CatalogAuditTemplateOverrideProvider` checks `ILocalizationOverrideProvider` and `ILocalizationCatalogRegistry` for both `<keyPrefix><eventCode>` (for example, `audit.user.role_changed`) and direct `<eventCode>` keys using stack-allocated key spans.

`LocalizedAuditRecordFormatter.FormatRecord(...)` renders persisted `AuditRecord` payloads without reflection:
- Automatically upcasts historical payloads when both `IAuditEventCatalog` and `IAuditUpcasterPipeline` are present (`record.EventVersion < descriptor.Version`).
- Routes tenant-scoped overrides using `record.ScopeId`.
- Exposes trusted envelope fields (`eventCode`, `category`, `severity`, `occurredAt`, `actor`, `target`, `scope`, `scopeType`) alongside scalar JSON fields extracted from `PayloadUtf8` and `ExtraUtf8`.

## Translation Coverage Verification

Verify that every event declared in an `IAuditEventCatalog` has translations in a single `ILocalizationCatalog` or across an entire `ILocalizationCatalogRegistry`:

```csharp
var coverage = AuditLocalizationCoverageBridge.ComputeCoverage(
   auditCatalog,
   localizationRegistry,
   language: "de",
   keyPrefix: "audit.");
```
