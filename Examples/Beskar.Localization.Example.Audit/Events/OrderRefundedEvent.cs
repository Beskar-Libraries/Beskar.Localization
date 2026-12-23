using Beskar.Audit.Contracts.Attributes;
using Beskar.Audit.Contracts.Enums;

namespace Beskar.Localization.Example.Audit.Events;

/// <summary>
/// Source-generated Beskar.Audit event recorded when a billing refund is issued for an order.
/// </summary>
[AuditEvent(
   "billing.order.refunded",
   Category = "Billing",
   Severity = AuditSeverity.Info,
   Template = "{ActorId} refunded order {OrderId} ({Amount:N2} {Currency}).")]
public readonly partial record struct OrderRefundedEvent(
   [property: AuditScope("workspace")] string WorkspaceId,
   [property: AuditActor] string ActorId,
   [property: AuditTarget] string OrderId,
   decimal Amount,
   string Currency,
   int ItemCount);
