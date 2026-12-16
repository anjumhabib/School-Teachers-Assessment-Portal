using System.Text.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Storage;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Entities.Storage;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EduScope.Infrastructure.Services;

public class FileStorageService : IFileStorageService
{
    private readonly EduScopeDbContext _context;
    private readonly IHostEnvironment _environment;
    private readonly IStorageProvider _storageProvider;
    private readonly IFileMalwareScanner _malwareScanner;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly StorageOptions _options;
    private readonly ILogger<FileStorageService> _logger;

    public FileStorageService(
        EduScopeDbContext context,
        IHostEnvironment environment,
        IStorageProvider storageProvider,
        IFileMalwareScanner malwareScanner,
        ICurrentTenantContext tenantContext,
        IOptions<StorageOptions> options,
        ILogger<FileStorageService> logger)
    {
        _context = context;
        _environment = environment;
        _storageProvider = storageProvider;
        _malwareScanner = malwareScanner;
        _tenantContext = tenantContext;
        _options = options.Value;
        _logger = logger;
    }

    public Task<FileUploadResponseDto> SaveFileAsync(
        Guid tenantId,
        Guid? schoolId,
        Guid? branchId,
        string originalFileName,
        string contentType,
        Stream fileStream,
        CancellationToken ct = default)
    {
        return SaveFileAsync(
            tenantId,
            schoolId,
            branchId,
            _tenantContext.UserId,
            _tenantContext.UserEmail,
            originalFileName,
            contentType,
            fileStream,
            parentEntityType: null,
            parentEntityId: null,
            ct);
    }

    public async Task<FileUploadResponseDto> SaveFileAsync(
        Guid tenantId,
        Guid? schoolId,
        Guid? branchId,
        Guid? uploadedByUserId,
        string? actorEmail,
        string originalFileName,
        string contentType,
        Stream fileStream,
        string? parentEntityType = null,
        Guid? parentEntityId = null,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            throw new UnauthorizedAccessException("A valid tenant context is required to upload evidence.");

        var maxBytes = _options.MaxFileSizeBytes > 0
            ? _options.MaxFileSizeBytes
            : EvidenceFileValidationPolicy.DefaultMaxFileSizeBytes;

        var tempBufferPath = Path.Combine(Path.GetTempPath(), $"eduscope_upload_{Guid.NewGuid():N}.tmp");
        ValidatedEvidenceFile validated;
        try
        {
            await using (var tempStream = new FileStream(
                tempBufferPath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None,
                bufferSize: 64 * 1024,
                useAsync: true))
            {
                validated = await EvidenceFileValidationPolicy.ValidateAndCopyToAsync(
                    originalFileName,
                    contentType,
                    fileStream,
                    tempStream,
                    maxBytes,
                    ct);

                tempStream.Position = 0;
                var scanResult = await _malwareScanner.ScanAsync(tempStream, validated.SafeFileName, ct);
                var requireScan = _options.RequireMalwareScan ?? (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"));

                if (!scanResult.IsClean)
                {
                    await RecordAuditSafeAsync(
                        tenantId,
                        schoolId,
                        branchId,
                        uploadedByUserId,
                        actorEmail,
                        "EvidenceFile.ValidationRejected",
                        Guid.Empty,
                        new { validated.SafeFileName, Reason = "MalwareScanRejected", scanResult.ScannerName },
                        ct);
                    throw new InvalidOperationException("The uploaded file was rejected by the security scanner.");
                }

                if (requireScan && !scanResult.WasScanned)
                {
                    await RecordAuditSafeAsync(
                        tenantId,
                        schoolId,
                        branchId,
                        uploadedByUserId,
                        actorEmail,
                        "EvidenceFile.ScanUnavailableRejected",
                        Guid.Empty,
                        new { validated.SafeFileName, Reason = "MalwareScannerUnavailable", scanResult.ScannerName },
                        ct);
                    throw new InvalidOperationException("File upload rejected: required malware scanning is currently unavailable.");
                }

                var scanStatus = scanResult.WasScanned ? MalwareScanStatus.Clean : MalwareScanStatus.UnscannedDevOnly;
                var scannerName = scanResult.ScannerName;
                DateTime? scannedAtUtc = scanResult.WasScanned ? DateTime.UtcNow : null;

                var fileId = Guid.NewGuid();
                var now = DateTime.UtcNow;
                var storageKey = $"{tenantId:N}/{now:yyyy}/{now:MM}/{fileId:N}{validated.Extension}";

                var strategy = _context.Database.CreateExecutionStrategy();
                return await strategy.ExecuteAsync(async () =>
                {
                    bool physicalFileSaved = false;
                    await using var tx = _context.Database.IsSqlServer()
                        ? await _context.Database.BeginTransactionAsync(ct)
                        : null;

                    try
                    {
                        if (_options.TenantQuotaBytes > 0)
                        {
                            if (tx != null)
                            {
                                var lockResource = $"EduScope_StorageQuota_{tenantId:N}";
                                var lockTimeoutMs = _options.QuotaLockTimeoutMs > 0 ? _options.QuotaLockTimeoutMs : 10000;
                                var rcParam = new Microsoft.Data.SqlClient.SqlParameter("@rc", System.Data.SqlDbType.Int)
                                {
                                    Direction = System.Data.ParameterDirection.Output
                                };
                                var resParam = new Microsoft.Data.SqlClient.SqlParameter("@res", System.Data.SqlDbType.NVarChar, 255)
                                {
                                    Value = lockResource
                                };
                                var timeoutParam = new Microsoft.Data.SqlClient.SqlParameter("@timeout", System.Data.SqlDbType.Int)
                                {
                                    Value = lockTimeoutMs
                                };
                                await _context.Database.ExecuteSqlRawAsync(
                                    "EXEC @rc = sp_getapplock @Resource = @res, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout",
                                    new object[] { rcParam, resParam, timeoutParam },
                                    ct);
                                var lockRc = rcParam.Value is int i ? i : -999;
                                if (lockRc < 0)
                                {
                                    throw new InvalidOperationException($"Unable to acquire storage quota lock (status {lockRc}). Please try again.");
                                }
                            }

                            var usedBytes = await _context.FileAttachments
                                .IgnoreQueryFilters()
                                .AsNoTracking()
                                .Where(f => f.TenantId == tenantId && !f.IsDeleted)
                                .SumAsync(f => (long?)f.FileSizeBytes, ct) ?? 0L;

                            if (usedBytes + validated.FileSizeBytes > _options.TenantQuotaBytes)
                            {
                                throw new InvalidOperationException(
                                    "Your organization's evidence storage limit has been reached. Please contact your administrator.");
                            }
                        }

                        tempStream.Position = 0;
                        await _storageProvider.SaveAsync(storageKey, tempStream, ct);
                        physicalFileSaved = true;

                        var attachment = new FileAttachment
                        {
                            Id = fileId,
                            TenantId = tenantId,
                            SchoolId = schoolId,
                            BranchId = branchId,
                            OriginalFileName = validated.SafeFileName,
                            StoredFileName = $"{fileId:N}{validated.Extension}",
                            ContentType = validated.CanonicalContentType,
                            FileSizeBytes = validated.FileSizeBytes,
                            RelativePath = storageKey,
                            StorageProvider = _storageProvider.ProviderName,
                            StorageKey = storageKey,
                            Sha256Hash = validated.Sha256Hash,
                            UploadedByUserId = uploadedByUserId,
                            ParentEntityType = parentEntityType,
                            ParentEntityId = parentEntityId,
                            MalwareScanStatus = scanStatus,
                            MalwareScannerName = scannerName,
                            ScannedAtUtc = scannedAtUtc
                        };

                        _context.FileAttachments.Add(attachment);
                        _context.AuditLogs.Add(new AuditLog
                        {
                            TenantId = tenantId,
                            SchoolId = schoolId,
                            BranchId = branchId,
                            UserId = uploadedByUserId == Guid.Empty ? null : uploadedByUserId,
                            UserEmail = actorEmail,
                            Action = "EvidenceFile.Uploaded",
                            EntityType = nameof(FileAttachment),
                            EntityId = attachment.Id.ToString(),
                            NewValuesJson = JsonSerializer.Serialize(new
                            {
                                attachment.OriginalFileName,
                                attachment.ContentType,
                                attachment.FileSizeBytes,
                                attachment.Sha256Hash,
                                attachment.StorageProvider,
                                attachment.ParentEntityType,
                                attachment.ParentEntityId,
                                MalwareScanStatus = attachment.MalwareScanStatus.ToString(),
                                attachment.MalwareScannerName
                            }),
                            TimestampUtc = now
                        });

                        await _context.SaveChangesAsync(ct);
                        if (tx != null)
                        {
                            await tx.CommitAsync(ct);
                        }

                        _logger.LogInformation(
                            "Saved evidence attachment '{FileId}' ({ContentType}, {SizeBytes} bytes, Scan={ScanStatus}) for Tenant {TenantId}",
                            attachment.Id, attachment.ContentType, attachment.FileSizeBytes, attachment.MalwareScanStatus, tenantId);

                        return new FileUploadResponseDto
                        {
                            FileId = attachment.Id,
                            FileName = attachment.OriginalFileName,
                            ContentType = attachment.ContentType,
                            FileSizeBytes = attachment.FileSizeBytes,
                            DownloadUrl = $"/api/v1/attachments/{attachment.Id}"
                        };
                    }
                    catch
                    {
                        if (tx != null)
                        {
                            try { await tx.RollbackAsync(CancellationToken.None); } catch { }
                        }
                        if (physicalFileSaved)
                        {
                            try
                            {
                                await _storageProvider.DeleteIfExistsAsync(storageKey, CancellationToken.None);
                            }
                            catch (Exception cleanupEx)
                            {
                                _logger.LogWarning(cleanupEx, "Failed to clean up physical file '{StorageKey}' after DB save failure.", storageKey);
                            }
                        }
                        throw;
                    }
                });
            }
        }
        finally
        {
            TryDeleteTempFile(tempBufferPath);
        }
    }

    public async Task<(Stream stream, string contentType, string fileName)?> GetFileAsync(
        Guid fileId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return null;

        var attachment = await _context.FileAttachments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.TenantId == tenantId && !f.IsDeleted, ct);

        if (attachment == null)
            return null;

        var stream = await OpenAttachmentStreamAsync(attachment, ct);
        if (stream == null)
            return null;

        var safeName = SafeDownloadFileName(attachment.OriginalFileName);
        return (stream, attachment.ContentType, safeName);
    }

    public async Task<(Stream stream, string contentType, string fileName)?> GetAuthorizedFileAsync(
        Guid fileId,
        CancellationToken ct = default)
    {
        var attachment = await _context.FileAttachments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted, ct);

        if (attachment == null)
            return null;

        if (attachment.MalwareScanStatus == MalwareScanStatus.Quarantined ||
            attachment.MalwareScanStatus == MalwareScanStatus.ScanFailed)
        {
            await RecordAuditSafeAsync(
                attachment.TenantId,
                attachment.SchoolId,
                attachment.BranchId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                "EvidenceFile.QuarantinedAccessBlocked",
                attachment.Id,
                new { MalwareScanStatus = attachment.MalwareScanStatus.ToString() },
                ct);
            return null;
        }

        var requireScan = _options.RequireMalwareScan ?? (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"));
        if (requireScan && (!Enum.IsDefined(attachment.MalwareScanStatus) || attachment.MalwareScanStatus != MalwareScanStatus.Clean))
        {
            await RecordAuditSafeAsync(
                attachment.TenantId,
                attachment.SchoolId,
                attachment.BranchId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                "EvidenceFile.UnscannedAccessBlocked",
                attachment.Id,
                new { MalwareScanStatus = attachment.MalwareScanStatus.ToString() },
                ct);
            return null;
        }

        var decision = await EvidenceAuthorizationHelper.CanReadAttachmentAsync(_context, _tenantContext, attachment, ct);
        if (!decision.IsAllowed)
        {
            if (_tenantContext.TenantId != Guid.Empty && attachment.TenantId == _tenantContext.TenantId)
            {
                await RecordAuditSafeAsync(
                    attachment.TenantId,
                    attachment.SchoolId,
                    attachment.BranchId,
                    _tenantContext.UserId,
                    _tenantContext.UserEmail,
                    "EvidenceFile.AccessDenied",
                    attachment.Id,
                    new { decision.ParentEntityType, decision.ParentEntityId },
                    ct);
            }
            return null;
        }

        var stream = await OpenAttachmentStreamAsync(attachment, ct);
        if (stream == null)
            return null;

        await RecordAuditSafeAsync(
            attachment.TenantId,
            attachment.SchoolId,
            attachment.BranchId,
            _tenantContext.UserId,
            _tenantContext.UserEmail,
            "EvidenceFile.Downloaded",
            attachment.Id,
            new
            {
                attachment.OriginalFileName,
                attachment.ContentType,
                attachment.FileSizeBytes,
                decision.ParentEntityType,
                decision.ParentEntityId
            },
            ct);

        var safeName = SafeDownloadFileName(attachment.OriginalFileName);
        return (stream, attachment.ContentType, safeName);
    }

    public async Task<FileAttachmentDto?> GetAuthorizedMetadataAsync(
        Guid fileId,
        CancellationToken ct = default)
    {
        var attachment = await _context.FileAttachments
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted, ct);

        if (attachment == null)
            return null;

        if (attachment.MalwareScanStatus == MalwareScanStatus.Quarantined ||
            attachment.MalwareScanStatus == MalwareScanStatus.ScanFailed)
        {
            await RecordAuditSafeAsync(
                attachment.TenantId,
                attachment.SchoolId,
                attachment.BranchId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                "EvidenceFile.QuarantinedAccessBlocked",
                attachment.Id,
                new { MalwareScanStatus = attachment.MalwareScanStatus.ToString() },
                ct);
            return null;
        }

        var requireScan = _options.RequireMalwareScan ?? (!_environment.IsDevelopment() && !_environment.IsEnvironment("Testing"));
        if (requireScan && (!Enum.IsDefined(attachment.MalwareScanStatus) || attachment.MalwareScanStatus != MalwareScanStatus.Clean))
        {
            await RecordAuditSafeAsync(
                attachment.TenantId,
                attachment.SchoolId,
                attachment.BranchId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                "EvidenceFile.UnscannedAccessBlocked",
                attachment.Id,
                new { MalwareScanStatus = attachment.MalwareScanStatus.ToString() },
                ct);
            return null;
        }

        var decision = await EvidenceAuthorizationHelper.CanReadAttachmentAsync(_context, _tenantContext, attachment, ct);
        if (!decision.IsAllowed)
            return null;

        return new FileAttachmentDto
        {
            Id = attachment.Id,
            OriginalFileName = attachment.OriginalFileName,
            ContentType = attachment.ContentType,
            FileSizeBytes = attachment.FileSizeBytes,
            Description = attachment.Description,
            CreatedAtUtc = attachment.CreatedAtUtc,
            UploadedByUserId = attachment.UploadedByUserId,
            ParentEntityType = decision.ParentEntityType ?? attachment.ParentEntityType,
            ParentEntityId = decision.ParentEntityId ?? attachment.ParentEntityId,
            Sha256Hash = attachment.Sha256Hash
        };
    }

    public async Task<bool> LinkFileToParentAsync(
        Guid fileId,
        Guid tenantId,
        string parentEntityType,
        Guid parentEntityId,
        CancellationToken ct = default)
    {
        var attachment = await _context.FileAttachments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == fileId && f.TenantId == tenantId && !f.IsDeleted, ct);

        if (attachment == null)
            return false;

        if (string.IsNullOrWhiteSpace(attachment.ParentEntityType))
        {
            attachment.ParentEntityType = parentEntityType;
            attachment.ParentEntityId = parentEntityId;
        }

        return true;
    }

    public async Task<bool> DeleteFileAsync(Guid fileId, CancellationToken ct = default)
    {
        var attachment = await _context.FileAttachments
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == fileId && !f.IsDeleted, ct);

        if (attachment == null)
            return false;

        var decision = await EvidenceAuthorizationHelper.CanDeleteAttachmentAsync(_context, _tenantContext, attachment, ct);
        if (!decision.IsAllowed)
            throw new UnauthorizedAccessException("You do not have permission to delete this evidence file.");

        attachment.IsDeleted = true;
        attachment.DeletedAtUtc = DateTime.UtcNow;
        attachment.DeletedBy = _tenantContext.UserEmail;

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = attachment.TenantId,
            SchoolId = attachment.SchoolId,
            BranchId = attachment.BranchId,
            UserId = _tenantContext.UserId == Guid.Empty ? null : _tenantContext.UserId,
            UserEmail = _tenantContext.UserEmail,
            Action = "EvidenceFile.Deleted",
            EntityType = nameof(FileAttachment),
            EntityId = attachment.Id.ToString(),
            OldValuesJson = JsonSerializer.Serialize(new
            {
                attachment.OriginalFileName,
                attachment.FileSizeBytes,
                decision.ParentEntityType,
                decision.ParentEntityId
            }),
            TimestampUtc = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(attachment.StorageKey))
        {
            try
            {
                await _storageProvider.DeleteIfExistsAsync(attachment.StorageKey, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Soft-deleted attachment '{FileId}' in DB, but failed to delete physical file '{StorageKey}'.", fileId, attachment.StorageKey);
            }
        }

        return true;
    }

    public async Task<int> CleanupOrphanedFilesAsync(TimeSpan olderThan, CancellationToken ct = default)
    {
        var cutoffUtc = DateTime.UtcNow - olderThan;

        // Only consider files created with the new StorageKey scheme that were never linked to any parent entity
        var candidateOrphans = await _context.FileAttachments
            .IgnoreQueryFilters()
            .Where(f => !f.IsDeleted &&
                        f.StorageKey != null &&
                        f.ParentEntityType == null &&
                        f.CreatedAtUtc < cutoffUtc)
            .ToListAsync(ct);

        if (candidateOrphans.Count == 0)
            return 0;

        var candidateIds = candidateOrphans.Select(f => f.Id).ToList();

        var linkedAssessmentIds = await _context.AssessmentResponses
            .IgnoreQueryFilters()
            .Where(r => r.AttachmentFileId.HasValue && candidateIds.Contains(r.AttachmentFileId.Value))
            .Select(r => r.AttachmentFileId!.Value)
            .ToListAsync(ct);

        var linkedFormIds = await _context.TeacherFormResponses
            .IgnoreQueryFilters()
            .Where(r => r.AttachmentFileId.HasValue && candidateIds.Contains(r.AttachmentFileId.Value))
            .Select(r => r.AttachmentFileId!.Value)
            .ToListAsync(ct);

        var linkedCaUpdateIds = await _context.CorrectiveActionUpdates
            .IgnoreQueryFilters()
            .Where(u => u.EvidenceFileId.HasValue && candidateIds.Contains(u.EvidenceFileId.Value))
            .Select(u => u.EvidenceFileId!.Value)
            .ToListAsync(ct);

        var linkedCaHistoryIds = await _context.CorrectiveActionHistories
            .IgnoreQueryFilters()
            .Where(h => h.EvidenceFileId.HasValue && candidateIds.Contains(h.EvidenceFileId.Value))
            .Select(h => h.EvidenceFileId!.Value)
            .ToListAsync(ct);

        var linkedSchoolLogoIds = await _context.Schools
            .IgnoreQueryFilters()
            .Where(s => s.LogoFileId.HasValue && candidateIds.Contains(s.LogoFileId.Value))
            .Select(s => s.LogoFileId!.Value)
            .ToListAsync(ct);

        var allLinked = new HashSet<Guid>(linkedAssessmentIds
            .Concat(linkedFormIds)
            .Concat(linkedCaUpdateIds)
            .Concat(linkedCaHistoryIds)
            .Concat(linkedSchoolLogoIds));

        int cleaned = 0;
        var now = DateTime.UtcNow;
        foreach (var orphan in candidateOrphans)
        {
            if (allLinked.Contains(orphan.Id))
                continue;

            orphan.IsDeleted = true;
            orphan.DeletedAtUtc = now;
            orphan.DeletedBy = "System.OrphanCleanup";
            cleaned++;

            if (!string.IsNullOrWhiteSpace(orphan.StorageKey))
            {
                try
                {
                    await _storageProvider.DeleteIfExistsAsync(orphan.StorageKey, ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Orphan cleanup failed to delete physical file '{StorageKey}'.", orphan.StorageKey);
                }
            }
        }

        if (cleaned > 0)
        {
            await _context.SaveChangesAsync(ct);
        }

        return cleaned;
    }

    private async Task<Stream?> OpenAttachmentStreamAsync(FileAttachment attachment, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(attachment.StorageKey))
        {
            var providerStream = await _storageProvider.OpenReadAsync(attachment.StorageKey, ct);
            if (providerStream != null)
                return providerStream;
        }

        // Historical compatibility fallback: legacy RelativePath under ContentRootPath/App_Data/uploads
        if (!string.IsNullOrWhiteSpace(attachment.RelativePath))
        {
            var legacyBase = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, "App_Data", "uploads"));
            var fullPath = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, attachment.RelativePath));
            var basePrefix = legacyBase.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (fullPath.StartsWith(basePrefix, StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
            {
                return new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, useAsync: true);
            }
        }

        _logger.LogWarning("Physical evidence file missing for attachment '{FileId}'.", attachment.Id);
        return null;
    }

    private async Task RecordAuditSafeAsync(
        Guid tenantId,
        Guid? schoolId,
        Guid? branchId,
        Guid? userId,
        string? userEmail,
        string action,
        Guid entityId,
        object details,
        CancellationToken ct)
    {
        try
        {
            _context.AuditLogs.Add(new AuditLog
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                UserId = userId == Guid.Empty ? null : userId,
                UserEmail = userEmail,
                Action = action,
                EntityType = nameof(FileAttachment),
                EntityId = entityId.ToString(),
                NewValuesJson = JsonSerializer.Serialize(details),
                TimestampUtc = DateTime.UtcNow
            });
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to record audit log '{Action}' for attachment '{FileId}'.", action, entityId);
        }
    }

    private static string SafeDownloadFileName(string? originalFileName)
    {
        try
        {
            return EvidenceFileValidationPolicy.SanitizeFileName(originalFileName);
        }
        catch
        {
            return "evidence";
        }
    }

    private static void TryDeleteTempFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Best-effort temp cleanup
        }
    }
}
