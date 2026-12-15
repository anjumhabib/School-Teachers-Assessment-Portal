using EduScope.Contracts.Storage;

namespace EduScope.Application.Interfaces;

public interface IFileStorageService
{
    Task<FileUploadResponseDto> SaveFileAsync(
        Guid tenantId,
        Guid? schoolId,
        Guid? branchId,
        string originalFileName,
        string contentType,
        Stream fileStream,
        CancellationToken ct = default);

    Task<FileUploadResponseDto> SaveFileAsync(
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
        CancellationToken ct = default);

    Task<(Stream stream, string contentType, string fileName)?> GetFileAsync(
        Guid fileId,
        Guid tenantId,
        CancellationToken ct = default);

    Task<(Stream stream, string contentType, string fileName)?> GetAuthorizedFileAsync(
        Guid fileId,
        CancellationToken ct = default);

    Task<FileAttachmentDto?> GetAuthorizedMetadataAsync(
        Guid fileId,
        CancellationToken ct = default);

    Task<bool> LinkFileToParentAsync(
        Guid fileId,
        Guid tenantId,
        string parentEntityType,
        Guid parentEntityId,
        CancellationToken ct = default);

    Task<bool> DeleteFileAsync(
        Guid fileId,
        CancellationToken ct = default);

    Task<int> CleanupOrphanedFilesAsync(
        TimeSpan olderThan,
        CancellationToken ct = default);
}
