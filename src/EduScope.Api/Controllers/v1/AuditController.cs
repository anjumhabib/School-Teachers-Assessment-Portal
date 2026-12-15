using EduScope.Application.Interfaces;
using EduScope.Contracts.Audit;
using EduScope.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class AuditController : ControllerBase
{
    private readonly IAuditService _auditService;

    public AuditController(IAuditService auditService)
    {
        _auditService = auditService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AuditLogPageResponse>>> GetLogs(
        [FromQuery] AuditFilterRequest filter,
        CancellationToken ct)
    {
        try
        {
            var result = await _auditService.QueryLogsAsync(filter, ct);
            return Ok(ApiResponse<AuditLogPageResponse>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<AuditLogPageResponse>.Fail(ex.Message));
        }
    }

    [HttpGet("filters")]
    public async Task<ActionResult<ApiResponse<AuditFilterOptionsDto>>> GetFilters(CancellationToken ct)
    {
        try
        {
            var result = await _auditService.GetFilterOptionsAsync(ct);
            return Ok(ApiResponse<AuditFilterOptionsDto>.Ok(result));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<AuditFilterOptionsDto>.Fail(ex.Message));
        }
    }
}
