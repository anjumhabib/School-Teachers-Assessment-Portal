using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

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
    [EnableRateLimiting("upload-heavy")]
    [RequestSizeLimit(10 * 1024 * 1024 + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> UploadFile(IFormFile? file, CancellationToken ct)
    {
        if (Request.HasFormContentType && Request.Form.Files.Count > 1)
        {
            return BadRequest(ApiResponse<object>.Fail("Please upload one evidence file at a time."));
        }

        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("No file was uploaded or the file is empty."));
        }

        try
        {
            var tenantId = _tenantContext.TenantId;
            var schoolId = _tenantContext.SchoolId;
            var branchId = _tenantContext.ActiveBranchId;

            await using var stream = file.OpenReadStream();
            var result = await _storageService.SaveFileAsync(
                tenantId,
                schoolId,
                branchId,
                _tenantContext.UserId,
                _tenantContext.UserEmail,
                file.FileName,
                file.ContentType,
                stream,
                parentEntityType: null,
                parentEntityId: null,
                ct);

            return Ok(ApiResponse<FileUploadResponseDto>.Ok(result, "File uploaded successfully."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> DownloadFile(Guid id, [FromQuery] bool inline = false, CancellationToken ct = default)
    {
        var fileData = await _storageService.GetAuthorizedFileAsync(id, ct);
        if (fileData == null)
        {
            return NotFound(ApiResponse<object>.Fail("Evidence file was not found or access is denied."));
        }

        ApplySecureDownloadHeaders(Response);

        if (inline && EvidenceFileValidationPolicy.IsSafeInlinePreviewMimeType(fileData.Value.contentType))
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(fileData.Value.fileName);
            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
            return File(fileData.Value.stream, fileData.Value.contentType);
        }

        return File(fileData.Value.stream, fileData.Value.contentType, fileData.Value.fileName);
    }

    [HttpGet("{id:guid}/metadata")]
    public async Task<IActionResult> GetMetadata(Guid id, CancellationToken ct = default)
    {
        var meta = await _storageService.GetAuthorizedMetadataAsync(id, ct);
        if (meta == null)
        {
            return NotFound(ApiResponse<object>.Fail("Evidence file was not found or access is denied."));
        }

        ApplySecureDownloadHeaders(Response);
        return Ok(ApiResponse<FileAttachmentDto>.Ok(meta));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteFile(Guid id, CancellationToken ct = default)
    {
        try
        {
            var deleted = await _storageService.DeleteFileAsync(id, ct);
            if (!deleted)
            {
                return NotFound(ApiResponse<object>.Fail("Evidence file was not found or access is denied."));
            }

            return Ok(ApiResponse<object>.Ok(new { fileId = id }, "Evidence file removed."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    internal static void ApplySecureDownloadHeaders(HttpResponse response)
    {
        response.Headers[HeaderNames.CacheControl] = "private, no-store, no-cache, must-revalidate";
        response.Headers[HeaderNames.Pragma] = "no-cache";
        response.Headers["X-Content-Type-Options"] = "nosniff";
        response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        response.Headers["X-Frame-Options"] = "DENY";
    }
}
