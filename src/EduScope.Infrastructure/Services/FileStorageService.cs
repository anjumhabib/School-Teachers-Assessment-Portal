using EduScope.Application.Interfaces;
using EduScope.Contracts.Storage;
using EduScope.Domain.Entities.Storage;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class FileStorageService : IFileStorageService
{
    private readonly EduScopeDbContext _context;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<FileStorageService> _logger;

    private static readonly HashSet<string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/webp",
        "application/pdf",
        "application/msword",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "text/plain"
    };

    private const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    public FileStorageService(
        EduScopeDbContext context,
        IHostEnvironment environment,
        ILogger<FileStorageService> logger)
    {
        _context = context;
        _environment = environment;
        _logger = logger;
    }

    public async Task<FileUploadResponseDto> SaveFileAsync(
        Guid tenantId,
        Guid? schoolId,
        Guid? branchId,
        string originalFileName,
        string contentType,
        Stream fileStream,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(originalFileName))
        {
            throw new ArgumentException("File name cannot be empty.", nameof(originalFileName));
        }

        if (!AllowedMimeTypes.Contains(contentType))
        {
            throw new InvalidOperationException($"File type '{contentType}' is not permitted. Allowed types are images (JPEG, PNG, WEBP), PDF, and Word documents.");
        }

        if (fileStream.Length > MaxFileSizeBytes)
        {
            throw new InvalidOperationException($"File size ({fileStream.Length / (1024 * 1024)}MB) exceeds the maximum allowed limit of 10MB.");
        }

        string uploadsDir = Path.Combine(_environment.ContentRootPath, "App_Data", "uploads", tenantId.ToString());
        Directory.CreateDirectory(uploadsDir);

        string fileExt = Path.GetExtension(originalFileName);
        string safeOriginalName = Path.GetFileNameWithoutExtension(originalFileName);
        string storedFileName = $"{Guid.NewGuid()}_{safeOriginalName}{fileExt}";
        string fullPath = Path.Combine(uploadsDir, storedFileName);

        using (var fileDest = new FileStream(fullPath, FileMode.Create, FileAccess.Write))
        {
            await fileStream.CopyToAsync(fileDest, ct);
        }

        var attachment = new FileAttachment
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            OriginalFileName = Path.GetFileName(originalFileName),
            StoredFileName = storedFileName,
            ContentType = contentType,
            FileSizeBytes = fileStream.Length,
            RelativePath = Path.Combine("App_Data", "uploads", tenantId.ToString(), storedFileName)
        };

        _context.FileAttachments.Add(attachment);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Saved attachment '{OriginalName}' ({FileId}) for Tenant {TenantId}",
            originalFileName, attachment.Id, tenantId);

        return new FileUploadResponseDto
        {
            FileId = attachment.Id,
            FileName = attachment.OriginalFileName,
            ContentType = attachment.ContentType,
            FileSizeBytes = attachment.FileSizeBytes,
            DownloadUrl = $"/api/v1/attachments/{attachment.Id}"
        };
    }

    public async Task<(Stream stream, string contentType, string fileName)?> GetFileAsync(
        Guid fileId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        var attachment = await _context.FileAttachments
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.TenantId == tenantId && !f.IsDeleted, ct);

        if (attachment == null) return null;

        string fullPath = Path.Combine(_environment.ContentRootPath, attachment.RelativePath);
        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("File on disk not found for attachment '{FileId}' at path '{FullPath}'", fileId, fullPath);
            return null;
        }

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        return (stream, attachment.ContentType, attachment.OriginalFileName);
    }
}
