using EduScope.Contracts.TeacherForms;
using EduScope.Contracts.Templates;
using EduScope.Domain.Enums;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("teacher-forms")]
[Authorize]
public class TeacherFormsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;
    private readonly ILogger<TeacherFormsController> _logger;

    public TeacherFormsController(
        IEduScopeApiClient apiClient,
        ILogger<TeacherFormsController> logger)
    {
        _apiClient = apiClient;
        _logger = logger;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] string? tab, CancellationToken ct)
    {
        ViewBag.ActiveModule = "teacherForms";
        ViewBag.Title = "Teacher Progress Declarations — EduScope";
        ViewBag.CurrentTab = string.IsNullOrWhiteSpace(tab) ? "assigned" : tab.ToLowerInvariant();

        // Fetch all forms to allow accurate tab counts across Draft, Submitted, and Reviewed
        var allForms = await _apiClient.GetTeacherFormsAsync(cancellationToken: ct);
        ViewBag.AllForms = allForms;

        IReadOnlyList<TeacherFormDto> forms = ViewBag.CurrentTab switch
        {
            "assigned" => allForms.Where(f => f.Status == "Draft").ToList(),
            "submitted" => allForms.Where(f => f.Status is "Submitted" or "Reviewed").ToList(),
            _ => allForms
        };

        // Fetch eligible templates for assignment modal (active templates with published version)
        var allTemplates = await _apiClient.GetTemplatesAsync(cancellationToken: ct);
        var eligibleTemplates = allTemplates.Where(t => t.IsActive && t.CurrentPublishedVersionId.HasValue).ToList();
        ViewBag.EligibleTemplates = eligibleTemplates;

        // Fetch grades and sections for assignment modal cascading selectors
        var grades = await _apiClient.GetGradesAsync(cancellationToken: ct);
        ViewBag.Grades = grades.OrderBy(g => g.DisplayOrder).ThenBy(g => g.Name).ToList();

        var sections = await _apiClient.GetSectionsAsync(cancellationToken: ct);
        ViewBag.Sections = sections.OrderBy(s => s.GradeName).ThenBy(s => s.SectionName).ToList();

        // Deduplicate subjects cleanly by Name & Code
        var subjects = await _apiClient.GetSubjectsAsync(cancellationToken: ct);
        ViewBag.Subjects = subjects
            .GroupBy(s => s.Name.Trim().ToLowerInvariant())
            .Select(g => g.First())
            .OrderBy(s => s.Name)
            .ToList();

        // Fetch teachers
        var teachers = await _apiClient.GetStaffListAsync(role: "Teacher", cancellationToken: ct);
        ViewBag.Teachers = teachers.OrderBy(t => t.FullName).ToList();

        return View(forms);
    }

    [HttpPost("assign")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,HOD,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign([FromForm] AssignTeacherFormRequest request, CancellationToken ct)
    {
        if (request.TemplateId == Guid.Empty || request.TeacherUserId == Guid.Empty)
        {
            TempData["ErrorMessage"] = "Template and Teacher selection are required.";
            return RedirectToAction(nameof(Index));
        }

        var response = await _apiClient.AssignTeacherFormAsync(request, ct);
        if (response?.Success == true && response.Data != null)
        {
            TempData["SuccessMessage"] = $"Form '{response.Data.Title}' assigned to {response.Data.TeacherName} successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to assign teacher form.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        ViewBag.ActiveModule = "teacherForms";

        var form = await _apiClient.GetTeacherFormByIdAsync(id, ct);
        if (form == null)
        {
            TempData["ErrorMessage"] = $"Teacher form '{id}' was not found or access was denied.";
            return RedirectToAction(nameof(Index));
        }

        TemplateVersionDto? version = null;
        if (form.TemplateVersionId.HasValue && form.TemplateId.HasValue)
        {
            version = await _apiClient.GetTemplateVersionDetailsAsync(form.TemplateId.Value, form.TemplateVersionId.Value, ct);
        }

        ViewBag.Form = form;
        ViewBag.TemplateVersion = version;
        ViewBag.Title = $"{form.Title} — EduScope";

        return View("View", form);
    }

    [HttpGet("{id}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        ViewBag.ActiveModule = "teacherForms";

        var form = await _apiClient.GetTeacherFormByIdAsync(id, ct);
        if (form == null)
        {
            TempData["ErrorMessage"] = $"Teacher form '{id}' was not found or access was denied.";
            return RedirectToAction(nameof(Index));
        }

        if (form.Status != "Draft")
        {
            TempData["ErrorMessage"] = "This form has already been submitted and cannot be edited.";
            return RedirectToAction(nameof(Details), new { id });
        }

        TemplateVersionDto? version = null;
        if (form.TemplateVersionId.HasValue && form.TemplateId.HasValue)
        {
            version = await _apiClient.GetTemplateVersionDetailsAsync(form.TemplateId.Value, form.TemplateVersionId.Value, ct);
        }

        ViewBag.Form = form;
        ViewBag.TemplateVersion = version;
        ViewBag.Title = $"Fill Form: {form.Title} — EduScope";

        return View("Fill", form);
    }

    [HttpPost("{id}/draft")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveDraft(Guid id, [FromForm] IFormCollection formCollection, CancellationToken ct)
    {
        var request = ExtractSubmissionRequest(formCollection);
        var response = await _apiClient.SaveTeacherFormDraftAsync(id, new SaveTeacherFormDraftRequest
        {
            CoveragePercentage = request.CoveragePercentage,
            GeneralRemarks = request.GeneralRemarks,
            Responses = request.Responses
        }, ct);

        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = "Draft saved successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to save draft.";
        }

        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost("{id}/submit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(Guid id, [FromForm] IFormCollection formCollection, CancellationToken ct)
    {
        var request = ExtractSubmissionRequest(formCollection);
        var response = await _apiClient.SubmitTeacherFormAsync(id, request, ct);

        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = "Form submitted successfully!";
            return RedirectToAction(nameof(Details), new { id });
        }

        TempData["ErrorMessage"] = response?.Message ?? "Submission validation failed.";
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost("{id}/review")]
    [Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,BranchManager,SeniorCoordinator,Coordinator,HOD,SchoolAdmin")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(Guid id, [FromForm] string? reviewRemarks, CancellationToken ct)
    {
        var response = await _apiClient.ReviewTeacherFormAsync(id, reviewRemarks, ct);
        if (response?.Success == true)
        {
            TempData["SuccessMessage"] = "Teacher declaration reviewed and acknowledged successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to review teacher form.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private static SubmitTeacherFormRequest ExtractSubmissionRequest(IFormCollection form)
    {
        decimal? coverage = null;
        if (form.TryGetValue("CoveragePercentage", out var covVal) && decimal.TryParse(covVal, out var parsedCov))
        {
            coverage = parsedCov;
        }

        string? generalRemarks = form.TryGetValue("GeneralRemarks", out var remVal) ? remVal.ToString() : null;

        var responses = new List<TeacherFormResponseItem>();

        // Collect all distinct criterion GUIDs from form keys
        var criterionIds = form.Keys
            .Where(k => k.StartsWith("criterion_"))
            .Select(k =>
            {
                var parts = k.Split('_');
                return parts.Length >= 3 && Guid.TryParse(parts[^1], out var g) ? g : Guid.Empty;
            })
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();

        foreach (var cId in criterionIds)
        {
            var item = new TeacherFormResponseItem { CriterionId = cId };

            if (form.TryGetValue($"criterion_na_{cId}", out var naVal))
            {
                item.IsNotApplicable = string.Equals(naVal, "true", StringComparison.OrdinalIgnoreCase) ||
                                       string.Equals(naVal, "on", StringComparison.OrdinalIgnoreCase);
            }

            if (form.TryGetValue($"criterion_na_reason_{cId}", out var naReason))
            {
                item.NotApplicableReason = naReason.ToString();
            }

            if (form.TryGetValue($"criterion_score_{cId}", out var scoreVal) && decimal.TryParse(scoreVal, out var score))
            {
                item.NumericScore = score;
            }

            if (form.TryGetValue($"criterion_text_{cId}", out var textVal))
            {
                item.StringValue = textVal.ToString();
            }

            if (form.TryGetValue($"criterion_remarks_{cId}", out var remarksVal))
            {
                item.Remarks = remarksVal.ToString();
            }

            if (form.TryGetValue($"criterion_file_id_{cId}", out var fileIdVal) && Guid.TryParse(fileIdVal, out var fileId))
            {
                item.AttachmentFileId = fileId;
            }

            if (form.TryGetValue($"criterion_file_name_{cId}", out var fileNameVal))
            {
                item.AttachmentFileName = fileNameVal.ToString();
            }

            responses.Add(item);
        }

        return new SubmitTeacherFormRequest
        {
            CoveragePercentage = coverage,
            GeneralRemarks = generalRemarks,
            Responses = responses
        };
    }
}
