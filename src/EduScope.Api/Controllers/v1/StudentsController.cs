using EduScope.Application.Common.Exceptions;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Students;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class StudentsController : ControllerBase
{
    private readonly IStudentEnrollmentService _studentService;

    public StudentsController(IStudentEnrollmentService studentService)
    {
        _studentService = studentService;
    }

    [HttpGet]
    public async Task<IActionResult> GetStudents(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? sectionId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var students = await _studentService.GetStudentsAsync(branchId, sectionId, search, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StudentDto>>.Ok(students));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetStudentById(Guid id, CancellationToken cancellationToken)
    {
        var student = await _studentService.GetStudentByIdAsync(id, cancellationToken);
        if (student == null)
            return NotFound(ApiResponse<object>.Fail($"Student '{id}' not found."));

        return Ok(ApiResponse<StudentDto>.Ok(student));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> CreateStudent([FromBody] CreateStudentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var student = await _studentService.CreateStudentAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetStudentById), new { id = student.Id }, ApiResponse<StudentDto>.Ok(student, "Student enrolled successfully."));
        }
        catch (QuotaExceededException ex)
        {
            return StatusCode(402, ApiResponse<object>.Fail(ex.Message));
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

    [HttpPut("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> UpdateStudent(Guid id, [FromBody] UpdateStudentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var student = await _studentService.UpdateStudentAsync(id, request, cancellationToken);
            return Ok(ApiResponse<StudentDto>.Ok(student, "Student details updated successfully."));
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

    [HttpGet("{id}/enrollments")]
    public async Task<IActionResult> GetEnrollments(Guid id, CancellationToken cancellationToken)
    {
        var enrollments = await _studentService.GetStudentEnrollmentsAsync(id, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<StudentEnrollmentDto>>.Ok(enrollments));
    }

    [HttpPost("{id}/enroll")]
    [HttpPost("{id}/enrollments")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> EnrollStudent(Guid id, [FromBody] EnrollStudentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var enrollment = await _studentService.EnrollStudentAsync(id, request, cancellationToken);
            return Ok(ApiResponse<StudentEnrollmentDto>.Ok(enrollment, "Student enrolled in new session successfully."));
        }
        catch (QuotaExceededException ex)
        {
            return StatusCode(402, ApiResponse<object>.Fail(ex.Message));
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

    [HttpPost("{id}/enrollments/{enrollmentId}/transfer")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> TransferSection(Guid id, Guid enrollmentId, [FromBody] TransferSectionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var enrollment = await _studentService.TransferSectionAsync(id, enrollmentId, request, cancellationToken);
            return Ok(ApiResponse<StudentEnrollmentDto>.Ok(enrollment, "Student transferred to new section successfully."));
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

    [HttpPost("{id}/enrollments/{enrollmentId}/withdraw")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    public async Task<IActionResult> WithdrawStudent(Guid id, Guid enrollmentId, [FromBody] WithdrawStudentRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var enrollment = await _studentService.WithdrawStudentAsync(id, enrollmentId, request, cancellationToken);
            return Ok(ApiResponse<StudentEnrollmentDto>.Ok(enrollment, "Student withdrawn successfully."));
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

    [HttpGet("sections/{sectionId}/roster")]
    public async Task<IActionResult> GetSectionRoster(Guid sectionId, [FromQuery] Guid? sessionId, CancellationToken cancellationToken)
    {
        try
        {
            var roster = await _studentService.GetSectionRosterAsync(sectionId, sessionId, cancellationToken);
            return Ok(ApiResponse<ClassSectionRosterDto>.Ok(roster));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }
}
