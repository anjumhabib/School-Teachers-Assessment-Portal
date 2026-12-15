using EduScope.Application.Interfaces;
using EduScope.Contracts.Audit;
using EduScope.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[ApiController]
[Route("api/v1/support-access")]
[Authorize(Roles = "PlatformAdmin")]
public class SupportAccessController : ControllerBase
{
    private readonly ISupportAccessService _supportAccessService;

    public SupportAccessController(ISupportAccessService supportAccessService)
    {
        _supportAccessService = supportAccessService;
    }

    [HttpPost("sessions")]
    public async Task<ActionResult<ApiResponse<SupportSessionDto>>> StartSession(
        [FromBody] StartSupportSessionRequest request,
        CancellationToken ct)
    {
        try
        {
            var session = await _supportAccessService.StartSessionAsync(request, ct);
            return StatusCode(StatusCodes.Status201Created, ApiResponse<SupportSessionDto>.Ok(session, "Support access session activated."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<SupportSessionDto>.Fail(ex.Message));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<SupportSessionDto>.Fail(ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<SupportSessionDto>.Fail(ex.Message));
        }
    }

    [HttpPost("sessions/{id:guid}/end")]
    public async Task<ActionResult<ApiResponse<SupportSessionDto>>> EndSession(
        Guid id,
        [FromBody] EndSupportSessionRequest? request,
        CancellationToken ct)
    {
        try
        {
            var session = await _supportAccessService.EndSessionAsync(id, request, ct);
            if (session == null)
                return NotFound(ApiResponse<SupportSessionDto>.Fail("Support session not found."));

            return Ok(ApiResponse<SupportSessionDto>.Ok(session, "Support access session ended."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<SupportSessionDto>.Fail(ex.Message));
        }
    }

    [HttpGet("sessions/active")]
    public async Task<ActionResult<ApiResponse<SupportSessionDto?>>> GetActiveSession(
        [FromQuery] Guid? sessionId,
        CancellationToken ct)
    {
        try
        {
            var session = await _supportAccessService.GetActiveSessionAsync(sessionId, ct);
            return Ok(ApiResponse<SupportSessionDto?>.Ok(session));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<SupportSessionDto?>.Fail(ex.Message));
        }
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<SupportSessionDto>>>> GetRecentSessions(
        [FromQuery] int take = 20,
        CancellationToken ct = default)
    {
        try
        {
            var sessions = await _supportAccessService.GetRecentSessionsAsync(take, ct);
            return Ok(ApiResponse<IReadOnlyList<SupportSessionDto>>.Ok(sessions));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<IReadOnlyList<SupportSessionDto>>.Fail(ex.Message));
        }
    }
}
