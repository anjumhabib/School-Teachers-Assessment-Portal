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
}
