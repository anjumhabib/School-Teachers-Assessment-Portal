using EduScope.Contracts.Students;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("students")]
[Authorize]
public class StudentsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<StudentsController> _logger;

    public StudentsController(IEduScopeApiClient apiClient, ILogger<StudentsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? sectionId,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        ViewBag.ActiveModule = "students";
        ViewBag.Title = "Students & Class Enrollments — EduScope";

        var students = await _apiClient.GetStudentsAsync(branchId, sectionId, search, cancellationToken);
        var branches = await _apiClient.GetBranchesAsync(cancellationToken: cancellationToken);
        var sessions = await _apiClient.GetAcademicSessionsAsync(branchId, cancellationToken);
        var sections = await _apiClient.GetSectionsAsync(branchId: branchId, cancellationToken: cancellationToken);

        var viewModel = new StudentsIndexViewModel
        {
            Students = students,
            Branches = branches,
            Sessions = sessions,
            Sections = sections,
            SelectedSectionId = sectionId,
            SelectedBranchId = branchId,
            SearchTerm = search,
            SuccessMessage = TempData["SuccessMessage"] as string,
            ErrorMessage = TempData["ErrorMessage"] as string
        };

        return View(viewModel);
    }

    [HttpPost("enroll")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollStudent([FromForm] CreateStudentRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.RollNumber) || request.ClassSectionId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Student Name, Roll Number, and Class Section are required.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.CreateStudentAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Student '{request.FullName}' (Roll: {request.RollNumber}) enrolled successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to enroll student.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("enroll-existing")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EnrollExistingStudent(
        [FromForm] Guid studentId,
        [FromForm] EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (studentId == Guid.Empty || request.AcademicSessionId == Guid.Empty || request.ClassSectionId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Student, Academic Session, and Class Section are required.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.EnrollStudentAsync(studentId, request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = "Student enrolled successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to enroll student.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("transfer")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TransferSection(
        [FromForm] Guid studentId,
        [FromForm] Guid currentEnrollmentId,
        [FromForm] TransferSectionRequest request,
        CancellationToken cancellationToken)
    {
        if (currentEnrollmentId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "This student has no active enrollment to transfer. Please enroll the student in a class section first.";
            return RedirectToAction(nameof(Index));
        }

        if (studentId == Guid.Empty || request.TargetClassSectionId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Invalid transfer request parameters.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.TransferStudentSectionAsync(studentId, currentEnrollmentId, request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = "Student successfully transferred to new class section.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to transfer student.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("withdraw")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WithdrawStudent(
        [FromForm] Guid studentId,
        [FromForm] Guid currentEnrollmentId,
        [FromForm] WithdrawStudentRequest request,
        CancellationToken cancellationToken)
    {
        if (studentId == Guid.Empty || currentEnrollmentId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Student and active enrollment are required to withdraw.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _apiClient.WithdrawStudentAsync(studentId, currentEnrollmentId, request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = "Student enrollment withdrawn successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to withdraw student.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id}/enrollments")]
    public async Task<IActionResult> GetStudentEnrollments(Guid id, CancellationToken cancellationToken)
    {
        var enrollments = await _apiClient.GetStudentEnrollmentsAsync(id, cancellationToken);
        return Json(enrollments);
    }
}
