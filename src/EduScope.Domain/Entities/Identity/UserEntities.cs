using EduScope.Domain.Common;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;

namespace EduScope.Domain.Entities.Identity;

public class User : AuditableEntity
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; } = true;
    public string? AvatarUrl { get; set; }

    public ICollection<UserTenantMembership> TenantMemberships { get; set; } = new List<UserTenantMembership>();
    public ICollection<UserScopeGrant> ScopeGrants { get; set; } = new List<UserScopeGrant>();
}

public class UserTenantMembership : AuditableEntity, ITenantScopedEntity
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    public SystemRole PrimaryRole { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UserScopeGrant : AuditableEntity, IBranchScopedEntity
{
    public Guid UserId { get; set; }
    public User? User { get; set; }

    public Guid TenantId { get; set; }
    public Guid SchoolId { get; set; }
    public School? School { get; set; }
    public Guid BranchId { get; set; }
    public Branch? Branch { get; set; }

    public SystemRole Role { get; set; }
    public string? ScopedGrade { get; set; }     // e.g. "Grade 7" or null for all
    public string? ScopedSection { get; set; }   // e.g. "A" or null for all
    public string? ScopedSubject { get; set; }   // e.g. "English" or null for all

    public DateTime? EffectiveFromUtc { get; set; }
    public DateTime? EffectiveToUtc { get; set; }
    public bool IsActive { get; set; } = true;
}
