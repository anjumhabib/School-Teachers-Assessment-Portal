using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.TeacherForms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/teacher-forms")]
public class TeacherFormsController : ControllerBase
{
    private readonly ITeacherFormService _formService;
    private readonly ICurrentTenantContext _tenantContext;

    public TeacherFormsController(
        ITeacherFormService formService,
        ICurrentTenantContext tenantContext)
    {
        _formService = formService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetTeacherForms(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? teacherUserId,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var tenantId = _tenantContext.TenantId;
        var currentUserId = _tenantContext.UserId;

        // If user is strictly a Teacher, they can only view forms assigned to themselves
        bool isSupervisor = User.IsInRole("PlatformAdmin") || User.IsInRole("Owner") || User.IsInRole("Principal") || 
                            User.IsInRole("AcademicHead") || User.IsInRole("BranchManager") || User.IsInRole("SeniorCoordinator") || 
                            User.IsInRole("Coordinator") || User.IsInRole("HOD") || User.IsInRole("SchoolAdmin");
        if (!isSupervisor)
        {
            teacherUserId = currentUserId;
        }

        var forms = await _formService.GetTeacherFormsAsync(tenantId, branchId, teacherUserId, status, ct);
        return Ok(ApiResponse<IReadOnlyList<TeacherFormDto>>.Ok(forms));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetTeacherFormById(Guid id, CancellationToken ct)
    {
        var currentUserId = _tenantContext.UserId;
        bool isSupervisor = User.IsInRole("PlatformAdmin") || User.IsInRole("Owner") || User.IsInRole("Principal") || 
                            User.IsInRole("AcademicHead") || User.IsInRole("BranchManager") || User.IsInRole("SeniorCoordinator") || 
                            User.IsInRole("Coordinator") || User.IsInRole("HOD") || User.IsInRole("SchoolAdmin");

        try
        {
            var form = await _formService.GetTeacherFormByIdAsync(id, currentUserId, isSupervisor, ct);
            if (form == null)
            {
                return NotFound(ApiResponse<object>.Fail($"Teacher form with ID '{id}' was not found."));
            }
            return Ok(ApiResponse<TeacherFormDto>.Ok(form));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost("assign")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,HOD,SchoolAdmin")]
    public async Task<IActionResult> AssignForm(
        [FromBody] AssignTeacherFormRequest request,
        CancellationToken ct)
    {
        try
        {
            var tenantId = _tenantContext.TenantId;
            var schoolId = _tenantContext.SchoolId ?? Guid.Empty;
            var branchId = _tenantContext.ActiveBranchId ?? Guid.Empty;
            var userEmail = _tenantContext.UserEmail ?? "system@eduscope.local";

            var form = await _formService.AssignFormAsync(tenantId, schoolId, branchId, request, userEmail, ct);
            return CreatedAtAction(nameof(GetTeacherFormById), new { id = form.Id }, ApiResponse<TeacherFormDto>.Ok(form, "Teacher form assigned successfully."));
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

    [HttpPut("{id}/draft")]
    public async Task<IActionResult> SaveDraft(
        Guid id,
        [FromBody] SaveTeacherFormDraftRequest request,
        CancellationToken ct)
    {
        try
        {
            var currentUserId = _tenantContext.UserId ?? Guid.Empty;
            bool isSupervisor = User.IsInRole("PlatformAdmin") || User.IsInRole("Owner") || User.IsInRole("Principal") || 
                                User.IsInRole("AcademicHead") || User.IsInRole("BranchManager") || User.IsInRole("SeniorCoordinator") || 
                                User.IsInRole("Coordinator") || User.IsInRole("HOD") || User.IsInRole("SchoolAdmin");

            var form = await _formService.SaveDraftAsync(id, request, currentUserId, isSupervisor, ct);
            return Ok(ApiResponse<TeacherFormDto>.Ok(form, "Draft saved successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/submit")]
    public async Task<IActionResult> SubmitForm(
        Guid id,
        [FromBody] SubmitTeacherFormRequest request,
        CancellationToken ct)
    {
        try
        {
            var currentUserId = _tenantContext.UserId ?? Guid.Empty;
            bool isSupervisor = User.IsInRole("PlatformAdmin") || User.IsInRole("Owner") || User.IsInRole("Principal") || 
                                User.IsInRole("AcademicHead") || User.IsInRole("BranchManager") || User.IsInRole("SeniorCoordinator") || 
                                User.IsInRole("Coordinator") || User.IsInRole("HOD") || User.IsInRole("SchoolAdmin");

            var form = await _formService.SubmitFormAsync(id, request, currentUserId, isSupervisor, ct);
            return Ok(ApiResponse<TeacherFormDto>.Ok(form, "Form submitted successfully."));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/review")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,HOD,SchoolAdmin")]
    public async Task<IActionResult> ReviewForm(
        Guid id,
        [FromBody] string? reviewRemarks,
        CancellationToken ct)
    {
        try
        {
            var reviewerId = _tenantContext.UserId ?? Guid.Empty;
            var reviewerName = _tenantContext.UserEmail ?? "Supervisor";
            var form = await _formService.ReviewFormAsync(id, reviewerId, reviewerName, reviewRemarks, ct);
            return Ok(ApiResponse<TeacherFormDto>.Ok(form, "Teacher form reviewed successfully."));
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
}
