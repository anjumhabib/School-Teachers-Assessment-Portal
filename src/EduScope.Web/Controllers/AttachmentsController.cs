using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Common;
using EduScope.Contracts.Storage;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace EduScope.Web.Controllers;

[Authorize]
public class AttachmentsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public AttachmentsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpPost("/attachments/upload")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(10 * 1024 * 1024 + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 10 * 1024 * 1024 + 64 * 1024)]
    public async Task<IActionResult> Upload(IFormFile? file, CancellationToken ct)
    {
        if (Request.HasFormContentType && Request.Form.Files.Count > 1)
        {
            return BadRequest(ApiResponse<object>.Fail("Please upload one evidence file at a time."));
        }

        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<object>.Fail("No file was selected or the file is empty."));
        }

        await using var stream = file.OpenReadStream();
        var result = await _apiClient.UploadAttachmentAsync(stream, file.FileName, file.ContentType, ct);
        if (result == null || !result.Success || result.Data == null)
        {
            return BadRequest(result ?? ApiResponse<FileUploadResponseDto>.Fail("Unable to upload the selected file."));
        }

        return Ok(result);
    }

    [HttpGet("/attachments/{id:guid}")]
    [HttpGet("/tasks/{parentId:guid}/attachments/{id:guid}")]
    [HttpGet("/assessments/{parentId:guid}/attachments/{id:guid}")]
    [HttpGet("/observations/{parentId:guid}/attachments/{id:guid}")]
    [HttpGet("/teacher-forms/{parentId:guid}/attachments/{id:guid}")]
    public async Task<IActionResult> Download(Guid id, [FromQuery] bool inline = false, CancellationToken ct = default)
    {
        var fileData = await _apiClient.DownloadAttachmentAsync(id, inline, ct);
        if (fileData == null)
        {
            return NotFound();
        }

        ApplySecureDownloadHeaders(Response);

        if (inline && EvidenceFileValidationPolicy.IsSafeInlinePreviewMimeType(fileData.Value.contentType))
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(fileData.Value.fileName);
            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
            return File(fileData.Value.bytes, fileData.Value.contentType);
        }

        return File(fileData.Value.bytes, fileData.Value.contentType, fileData.Value.fileName);
    }

    [HttpDelete("/attachments/{id:guid}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct = default)
    {
        var result = await _apiClient.DeleteAttachmentAsync(id, ct);
        if (result == null || !result.Success)
        {
            return BadRequest(result ?? ApiResponse<object>.Fail("Unable to remove the evidence file."));
        }

        return Ok(result);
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
