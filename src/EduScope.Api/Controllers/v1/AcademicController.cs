using EduScope.Application.Interfaces;
using EduScope.Contracts.Academic;
using EduScope.Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class AcademicController : ControllerBase
{
    private readonly IAcademicStructureService _academicService;

    public AcademicController(IAcademicStructureService academicService)
    {
        _academicService = academicService;
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var summary = await _academicService.GetSummaryAsync(branchId, cancellationToken);
        return Ok(ApiResponse<AcademicStructureSummaryDto>.Ok(summary));
    }

    #region Sessions

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var sessions = await _academicService.GetSessionsAsync(branchId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<AcademicSessionDto>>.Ok(sessions));
    }

    [HttpGet("sessions/{id}")]
    public async Task<IActionResult> GetSessionById(Guid id, CancellationToken cancellationToken)
    {
        var session = await _academicService.GetSessionByIdAsync(id, cancellationToken);
        if (session == null)
            return NotFound(ApiResponse<object>.Fail($"Academic session '{id}' not found."));

        return Ok(ApiResponse<AcademicSessionDto>.Ok(session));
    }

    [HttpPost("sessions")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateSession([FromBody] CreateAcademicSessionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _academicService.CreateSessionAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetSessionById), new { id = session.Id }, ApiResponse<AcademicSessionDto>.Ok(session, "Academic session created successfully."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("sessions/{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> UpdateSession(Guid id, [FromBody] UpdateAcademicSessionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var session = await _academicService.UpdateSessionAsync(id, request, cancellationToken);
            return Ok(ApiResponse<AcademicSessionDto>.Ok(session, "Academic session updated successfully."));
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

    [HttpPut("sessions/{id}/set-current")]
    [HttpPost("sessions/{id}/set-current")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> SetCurrentSession(Guid id, CancellationToken cancellationToken)
    {
        var success = await _academicService.SetCurrentSessionAsync(id, cancellationToken);
        if (!success)
            return NotFound(ApiResponse<object>.Fail($"Academic session '{id}' not found."));

        return Ok(ApiResponse<bool>.Ok(true, "Academic session set as current."));
    }

    #endregion

    #region Terms

    [HttpGet("sessions/{sessionId}/terms")]
    public async Task<IActionResult> GetTerms(Guid sessionId, CancellationToken cancellationToken)
    {
        var terms = await _academicService.GetTermsAsync(sessionId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<AcademicTermDto>>.Ok(terms));
    }

    [HttpPost("terms")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateTerm([FromBody] CreateAcademicTermRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var term = await _academicService.CreateTermAsync(request, cancellationToken);
            return Ok(ApiResponse<AcademicTermDto>.Ok(term, "Academic term created successfully."));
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

    #endregion

    #region Grades

    [HttpGet("grades")]
    public async Task<IActionResult> GetGrades([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var grades = await _academicService.GetGradesAsync(branchId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<GradeClassDto>>.Ok(grades));
    }

    [HttpPost("grades")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateGrade([FromBody] CreateGradeRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var grade = await _academicService.CreateGradeAsync(request, cancellationToken);
            return Ok(ApiResponse<GradeClassDto>.Ok(grade, "Grade created successfully."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    #endregion

    #region Sections

    [HttpGet("sections")]
    public async Task<IActionResult> GetSections([FromQuery] Guid? gradeId, [FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var sections = await _academicService.GetSectionsAsync(gradeId, branchId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<ClassSectionDto>>.Ok(sections));
    }

    [HttpGet("sections/{id}")]
    public async Task<IActionResult> GetSectionById(Guid id, CancellationToken cancellationToken)
    {
        var section = await _academicService.GetSectionByIdAsync(id, cancellationToken);
        if (section == null)
            return NotFound(ApiResponse<object>.Fail($"Section '{id}' not found."));

        return Ok(ApiResponse<ClassSectionDto>.Ok(section));
    }

    [HttpPost("sections")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateSection([FromBody] CreateSectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var section = await _academicService.CreateSectionAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetSectionById), new { id = section.Id }, ApiResponse<ClassSectionDto>.Ok(section, "Class section created successfully."));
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

    #endregion

    #region Subjects

    [HttpGet("subjects")]
    public async Task<IActionResult> GetSubjects([FromQuery] Guid? branchId, CancellationToken cancellationToken)
    {
        var subjects = await _academicService.GetSubjectsAsync(branchId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SubjectDto>>.Ok(subjects));
    }

    [HttpGet("subjects/{id}")]
    public async Task<IActionResult> GetSubjectById(Guid id, CancellationToken cancellationToken)
    {
        var subject = await _academicService.GetSubjectByIdAsync(id, cancellationToken);
        if (subject == null)
            return NotFound(ApiResponse<object>.Fail($"Subject '{id}' not found."));

        return Ok(ApiResponse<SubjectDto>.Ok(subject));
    }

    [HttpPost("subjects")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateSubject([FromBody] CreateSubjectRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var subject = await _academicService.CreateSubjectAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetSubjectById), new { id = subject.Id }, ApiResponse<SubjectDto>.Ok(subject, "Subject created successfully."));
        }
        catch (Exception ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    #endregion

    #region Teacher-Subject Mappings

    [HttpGet("offerings")]
    public async Task<IActionResult> GetOfferings([FromQuery] Guid? sessionId, [FromQuery] Guid? sectionId, [FromQuery] Guid? teacherId, CancellationToken cancellationToken)
    {
        var mappings = await _academicService.GetTeacherSubjectMappingsAsync(sessionId, sectionId, teacherId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<TeacherSubjectMappingDto>>.Ok(mappings));
    }

    [HttpPost("offerings")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,SchoolAdmin")]
    public async Task<IActionResult> CreateOffering([FromBody] CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var mapping = await _academicService.CreateTeacherSubjectMappingAsync(request, cancellationToken);
            return Ok(ApiResponse<TeacherSubjectMappingDto>.Ok(mapping, "Teacher-subject mapping saved successfully."));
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

    [HttpDelete("offerings/{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,SchoolAdmin")]
    public async Task<IActionResult> DeleteOffering(Guid id, CancellationToken cancellationToken)
    {
        var success = await _academicService.DeleteTeacherSubjectMappingAsync(id, cancellationToken);
        if (!success)
            return NotFound(ApiResponse<object>.Fail($"Mapping '{id}' not found."));

        return Ok(ApiResponse<bool>.Ok(true, "Teacher-subject mapping removed."));
    }

    #endregion
}
