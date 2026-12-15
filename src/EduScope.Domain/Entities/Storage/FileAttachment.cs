using EduScope.Domain.Common;

namespace EduScope.Domain.Entities.Storage;

public class FileAttachment : AuditableEntity, ITenantScopedEntity
{
    public Guid TenantId { get; set; }
    public Guid? SchoolId { get; set; }
    public Guid? BranchId { get; set; }

    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string RelativePath { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Phase 8.2: Secure storage metadata (additive, nullable for historical compatibility)
    public string StorageProvider { get; set; } = "Local";
    public string? StorageKey { get; set; }
    public string? Sha256Hash { get; set; }
    public Guid? UploadedByUserId { get; set; }
    public string? ParentEntityType { get; set; }
    public Guid? ParentEntityId { get; set; }
}
