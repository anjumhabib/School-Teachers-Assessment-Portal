using EduScope.Domain.Common;

namespace EduScope.Domain.Entities.Audit;

public enum SupportSessionStatus
{
    Active = 1,
    Ended = 2,
    Expired = 3,
    Revoked = 4
}

public enum SupportAccessMode
{
    ReadOnly = 1,
    DiagnosticAssisted = 2
}

public class SupportSession : BaseEntity
{
    public Guid PlatformAdminUserId { get; set; }
    public string PlatformAdminEmail { get; set; } = string.Empty;

    public Guid TargetTenantId { get; set; }
    public Guid? TargetSchoolId { get; set; }
    public Guid? TargetBranchId { get; set; }

    public string Reason { get; set; } = string.Empty;
    public SupportAccessMode AccessMode { get; set; } = SupportAccessMode.ReadOnly;
    public SupportSessionStatus Status { get; set; } = SupportSessionStatus.Active;

    public DateTime StartedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public string? EndedByEmail { get; set; }

    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}
