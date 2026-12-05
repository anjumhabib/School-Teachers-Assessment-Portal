using EduScope.Domain.Common;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Tenancy;

public class Tenant : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public TenantStatus Status { get; set; } = TenantStatus.Active;
    public string? PrimaryContactEmail { get; set; }
    public string? PrimaryContactPhone { get; set; }
    public string? TimeZoneId { get; set; } = "UTC";

    public ICollection<School> Schools { get; set; } = new List<School>();
}

public class School : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public ApprovalMode ApprovalMode { get; set; } = ApprovalMode.SingleTier;
    public ObservationReleaseMode ObservationReleaseMode { get; set; } = ObservationReleaseMode.AutoOnApproval;

    public ICollection<Branch> Branches { get; set; } = new List<Branch>();
}

public class Branch : AuditableEntity, IBranchScopedEntity
{
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public Guid SchoolId { get; set; }
    public School? School { get; set; }

    public Guid BranchId { get => Id; set => Id = value; }

    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string TimeZoneId { get; set; } = "UTC";
    public bool IsActive { get; set; } = true;
}
