using EduScope.Contracts.Tasks;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("assessments")]
[Authorize]
public class AssessmentsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public AssessmentsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? status,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? evaluatorUserId,
        [FromQuery] string? targetType,
        CancellationToken ct)
    {
        // Teachers without supervisory roles are redirected to their observations view
        if (User.IsInRole("Teacher") &&
            !User.IsInRole("Principal") &&
            !User.IsInRole("VicePrincipal") &&
            !User.IsInRole("AcademicHead") &&
            !User.IsInRole("SeniorCoordinator") &&
            !User.IsInRole("Coordinator") &&
            !User.IsInRole("HOD") &&
            !User.IsInRole("HeadOfDepartment") &&
            !User.IsInRole("SchoolAdmin") &&
            !User.IsInRole("Owner") &&
            !User.IsInRole("PlatformAdmin"))
        {
            return RedirectToAction("Index", "Observations");
        }

        ViewBag.ActiveModule = "assessments";
        ViewBag.Title = "Evaluations & Observations — EduScope";

        var list = await _apiClient.GetAssessmentsAsync(status, branchId, evaluatorUserId, targetType, ct);
        ViewBag.CurrentStatus = status ?? "all";
        ViewBag.TotalCount = list.Count;
        ViewBag.ApprovedCount = list.Count(a => a.Status == "Approved");
        ViewBag.SubmittedCount = list.Count(a => a.Status == "Submitted" || a.Status == "UnderReview");
        ViewBag.DraftCount = list.Count(a => a.Status == "Draft");

        return View(list);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> Details(string id, CancellationToken ct)
    {
        if (Guid.TryParse(id, out var guid))
        {
            var assessment = await _apiClient.GetAssessmentByIdAsync(guid, ct);
            if (assessment != null)
            {
                return RedirectToAction("Details", "Tasks", new { id = assessment.TaskOccurrenceId, instanceId = assessment.Id });
            }
        }

        // Default redirect by friendly code or id
        return RedirectToAction("Details", "Tasks", new { id });
    }
}
