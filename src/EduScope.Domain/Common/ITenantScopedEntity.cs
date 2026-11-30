namespace EduScope.Domain.Common;

public interface ISoftDeletable
{
    bool IsDeleted { get; set; }
    DateTime? DeletedAtUtc { get; set; }
    string? DeletedBy { get; set; }
}

public interface ITenantScopedEntity
{
    Guid TenantId { get; set; }
}

public interface IBranchScopedEntity : ITenantScopedEntity
{
    Guid SchoolId { get; set; }
    Guid BranchId { get; set; }
}
