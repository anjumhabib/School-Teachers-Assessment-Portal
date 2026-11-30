using EduScope.Contracts.Academic;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("academic")]
[Authorize]
public class AcademicController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<AcademicController> _logger;

    public AcademicController(IEduScopeApiClient apiClient, ILogger<AcademicController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? tab, CancellationToken cancellationToken)
    {
        ViewBag.ActiveModule = "academic";
        ViewBag.Title = "Academic Hierarchy & Configuration — EduScope";

        var summary = await _apiClient.GetAcademicSummaryAsync(cancellationToken: cancellationToken) ?? new AcademicStructureSummaryDto();
        var sessions = await _apiClient.GetAcademicSessionsAsync(cancellationToken: cancellationToken);
        var grades = await _apiClient.GetGradesAsync(cancellationToken: cancellationToken);
        var sections = await _apiClient.GetSectionsAsync(cancellationToken: cancellationToken);
        var subjects = await _apiClient.GetSubjectsAsync(cancellationToken: cancellationToken);
        var mappings = await _apiClient.GetTeacherSubjectMappingsAsync(cancellationToken: cancellationToken);
        var branches = await _apiClient.GetBranchesAsync(cancellationToken: cancellationToken);

        var viewModel = new AcademicIndexViewModel
        {
            Summary = summary,
            Sessions = sessions,
            Grades = grades,
            Sections = sections,
            Subjects = subjects,
            Mappings = mappings,
            Branches = branches,
            ActiveTab = !string.IsNullOrWhiteSpace(tab) ? tab.ToLowerInvariant() : "sections",
            SuccessMessage = TempData["SuccessMessage"] as string,
            ErrorMessage = TempData["ErrorMessage"] as string
        };

        return View(viewModel);
    }

    [HttpPost("sessions")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSession([FromForm] CreateAcademicSessionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            TempData["ErrorMessage"] = "Session name is required.";
            return RedirectToAction(nameof(Index), new { tab = "sessions" });
        }

        // Explicitly inspect Request.Form to guarantee 100% accurate boolean binding across all browser / client encodings
        if (Request.HasFormContentType)
        {
            if (Request.Form.TryGetValue("IsCurrent", out var isCurrentValues))
            {
                request.IsCurrent = isCurrentValues.Any(v =>
                    string.Equals(v, "true", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(v, "on", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(v, "1", StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                request.IsCurrent = false;
            }
        }

        var result = await _apiClient.CreateAcademicSessionAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Academic Session '{request.Name}' created successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create academic session.";
        }

        return RedirectToAction(nameof(Index), new { tab = "sessions" });
    }

    [HttpPost("sessions/set-current")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetCurrentSession([FromForm] Guid id, CancellationToken cancellationToken)
    {
        var success = await _apiClient.SetCurrentAcademicSessionAsync(id, cancellationToken);
        if (success)
        {
            TempData["SuccessMessage"] = "Current academic session updated.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to update current academic session.";
        }

        return RedirectToAction(nameof(Index), new { tab = "sessions" });
    }

    [HttpPost("grades")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateGrade([FromForm] CreateGradeRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            TempData["ErrorMessage"] = "Grade name is required.";
            return RedirectToAction(nameof(Index), new { tab = "classes" });
        }

        var result = await _apiClient.CreateGradeAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Grade '{request.Name}' created successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create grade.";
        }

        return RedirectToAction(nameof(Index), new { tab = "classes" });
    }

    [HttpPost("sections")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSection([FromForm] CreateSectionRequest request, CancellationToken cancellationToken)
    {
        if (request.GradeClassId == Guid.Empty || string.IsNullOrWhiteSpace(request.SectionName))
        {
            TempData["ErrorMessage"] = "Grade and Section name are required.";
            return RedirectToAction(nameof(Index), new { tab = "classes" });
        }

        var result = await _apiClient.CreateSectionAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Class Section '{result.Data?.FullName}' created successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create class section.";
        }

        return RedirectToAction(nameof(Index), new { tab = "classes" });
    }

    [HttpPost("subjects")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSubject([FromForm] CreateSubjectRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
        {
            TempData["ErrorMessage"] = "Subject Code and Name are required.";
            return RedirectToAction(nameof(Index), new { tab = "subjects" });
        }

        var result = await _apiClient.CreateSubjectAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = $"Subject '{request.Name}' ({request.Code}) added successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to create subject.";
        }

        return RedirectToAction(nameof(Index), new { tab = "subjects" });
    }

    [HttpPost("offerings")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateOffering([FromForm] CreateTeacherSubjectMappingRequest request, CancellationToken cancellationToken)
    {
        if (request.ClassSectionId == Guid.Empty || request.SubjectId == Guid.Empty || request.TeacherUserId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Please select a Section, Subject, and Teacher.";
            return RedirectToAction(nameof(Index), new { tab = "mappings" });
        }

        var result = await _apiClient.CreateTeacherSubjectMappingAsync(request, cancellationToken);
        if (result?.Success == true)
        {
            TempData["SuccessMessage"] = "Teacher offering allocation saved.";
        }
        else
        {
            TempData["ErrorMessage"] = result?.Message ?? "Failed to assign teacher offering.";
        }

        return RedirectToAction(nameof(Index), new { tab = "mappings" });
    }

    [HttpPost("offerings/delete")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOffering([FromForm] Guid id, CancellationToken cancellationToken)
    {
        var success = await _apiClient.DeleteTeacherSubjectMappingAsync(id, cancellationToken);
        if (success)
        {
            TempData["SuccessMessage"] = "Teacher offering mapping removed.";
        }
        else
        {
            TempData["ErrorMessage"] = "Failed to remove teacher offering mapping.";
        }

        return RedirectToAction(nameof(Index), new { tab = "mappings" });
    }
}
