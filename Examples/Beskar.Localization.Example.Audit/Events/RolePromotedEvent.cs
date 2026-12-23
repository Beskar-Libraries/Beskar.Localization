using Beskar.Audit.Contracts.Attributes;
using Beskar.Audit.Contracts.Enums;

namespace Beskar.Localization.Example.Audit.Events;

/// <summary>
/// Source-generated Beskar.Audit event recorded when an administrator promotes a member's role.
/// </summary>
[AuditEvent(
   "team.role.promoted",
   Category = "Security",
   Severity = AuditSeverity.Warning,
   Template = "{ActorId} promoted {MemberId} to {NewRole}.")]
public readonly partial record struct RolePromotedEvent(
   [property: AuditScope("workspace")] string WorkspaceId,
   [property: AuditActor] string ActorId,
   [property: AuditTarget] string MemberId,
   string NewRole);
