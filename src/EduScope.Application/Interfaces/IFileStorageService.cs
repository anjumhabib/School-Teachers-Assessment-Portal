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

    Task<(Stream stream, string contentType, string fileName)?> GetFileAsync(
        Guid fileId,
        Guid tenantId,
        CancellationToken ct = default);
}
