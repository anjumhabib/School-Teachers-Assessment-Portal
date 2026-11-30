using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Staff;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class StaffController : ControllerBase
{
    private readonly IStaffManagementService _staffService;

    public StaffController(IStaffManagementService staffService)
    {
        _staffService = staffService;
    }

    [HttpGet]
    public async Task<IActionResult> GetStaffList([FromQuery] Guid? branchId, [FromQuery] string? role, CancellationToken cancellationToken)
    {
        var staff = await _staffService.GetStaffListAsync(branchId, role, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StaffDto>>.Ok(staff));
    }

    [HttpGet("{userId}")]
    public async Task<IActionResult> GetStaffById(Guid userId, CancellationToken cancellationToken)
    {
        var staff = await _staffService.GetStaffByIdAsync(userId, cancellationToken);
        if (staff == null)
            return NotFound(ApiResponse<object>.Fail($"Staff member '{userId}' not found."));

        return Ok(ApiResponse<StaffDto>.Ok(staff));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateStaff([FromBody] CreateStaffRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var staff = await _staffService.CreateStaffAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetStaffById), new { userId = staff.UserId }, ApiResponse<StaffDto>.Ok(staff, "Staff account created successfully."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{userId}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> UpdateStaff(Guid userId, [FromBody] UpdateStaffRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var staff = await _staffService.UpdateStaffAsync(userId, request, cancellationToken);
            return Ok(ApiResponse<StaffDto>.Ok(staff, "Staff member updated successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpGet("{userId}/scopes")]
    public async Task<IActionResult> GetScopeGrants(Guid userId, CancellationToken cancellationToken)
    {
        var grants = await _staffService.GetScopeGrantsAsync(userId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<UserScopeGrantDto>>.Ok(grants));
    }

    [HttpPost("{userId}/scopes")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateScopeGrant(Guid userId, [FromBody] CreateScopeGrantRequest request, CancellationToken cancellationToken)
    {
        try
        {
            request.UserId = userId;
            var grant = await _staffService.CreateScopeGrantAsync(request, cancellationToken);
            return Ok(ApiResponse<UserScopeGrantDto>.Ok(grant, "Scope grant created successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpDelete("scopes/{grantId}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> RevokeScopeGrant(Guid grantId, CancellationToken cancellationToken)
    {
        var success = await _staffService.RevokeScopeGrantAsync(grantId, cancellationToken);
        if (!success)
            return NotFound(ApiResponse<object>.Fail($"Scope grant '{grantId}' not found."));

        return Ok(ApiResponse<bool>.Ok(true, "Scope grant revoked successfully."));
    }
}
