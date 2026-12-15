namespace EduScope.Contracts.Storage;

public class FileUploadResponseDto
{
    public Guid FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string DownloadUrl { get; set; } = string.Empty;
}

public class FileAttachmentDto
{
    public Guid Id { get; set; }
    public string OriginalFileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? UploadedByUserId { get; set; }
    public string? ParentEntityType { get; set; }
    public Guid? ParentEntityId { get; set; }
    public string? Sha256Hash { get; set; }
}
