using EduScope.Domain.Common;

namespace EduScope.Domain.Entities.Audit;

public class AuditLog : BaseEntity
{
    public Guid? TenantId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? UserId { get; set; }
    public string? UserEmail { get; set; }

    public string Action { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;

    // Phase 8.4 additive audit metadata (nullable for full historical compatibility)
    public string? ActorRole { get; set; }
    public string? Category { get; set; }
    public string? Outcome { get; set; }
    public string? Summary { get; set; }
    public string? CorrelationId { get; set; }
    public Guid? SupportSessionId { get; set; }
}
