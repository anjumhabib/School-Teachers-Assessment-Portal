using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/attachments")]
public class AttachmentsController : ControllerBase
{
    private readonly IFileStorageService _storageService;
    private readonly ICurrentTenantContext _tenantContext;

    public AttachmentsController(
        IFileStorageService storageService,
        ICurrentTenantContext tenantContext)
    {
        _storageService = storageService;
        _tenantContext = tenantContext;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadFile(IFormFile file, CancellationToken ct)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("No file was uploaded or the file is empty."));
        }

        try
        {
            var tenantId = _tenantContext.TenantId;
            var schoolId = _tenantContext.SchoolId;
            var branchId = _tenantContext.ActiveBranchId;

            using var stream = file.OpenReadStream();
            var result = await _storageService.SaveFileAsync(
                tenantId,
                schoolId,
                branchId,
                file.FileName,
                file.ContentType,
                stream,
                ct);

            return Ok(ApiResponse<FileUploadResponseDto>.Ok(result, "File uploaded successfully."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> DownloadFile(Guid id, CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        var fileData = await _storageService.GetFileAsync(id, tenantId, ct);
        if (fileData == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Attachment with ID '{id}' was not found."));
        }

        return File(fileData.Value.stream, fileData.Value.contentType, fileData.Value.fileName);
    }
}
