using EduScope.Contracts.Observations;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("observations")]
[Authorize]
public class ObservationsController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public ObservationsController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] string? tab,
        [FromQuery] string? search,
        CancellationToken ct)
    {
        ViewBag.ActiveModule = "observations";

        bool isAcademicSupervisor = User.IsInRole("Principal") ||
                                    User.IsInRole("VicePrincipal") ||
                                    User.IsInRole("AcademicHead") ||
                                    User.IsInRole("SeniorCoordinator") ||
                                    User.IsInRole("HOD") ||
                                    User.IsInRole("HeadOfDepartment");

        bool isOversight = User.IsInRole("SchoolAdmin") ||
                           User.IsInRole("Owner") ||
                           User.IsInRole("PlatformAdmin");

        bool isSupervisorMode = isAcademicSupervisor || isOversight;
        bool hasTeacherRole = User.IsInRole("Teacher");

        var vm = new ObservationsIndexViewModel
        {
            IsSupervisorMode = isSupervisorMode,
            IsTeacherMode = !isSupervisorMode || hasTeacherRole,
            CanRelease = isAcademicSupervisor,
            HasTeacherRole = hasTeacherRole,
            Search = search,
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        if (isSupervisorMode)
        {
            var allSupervisory = await _apiClient.GetSupervisoryObservationsAsync(
                new ObservationFilter { Search = search }, ct);

            var awaiting = allSupervisory.Where(o => !o.IsReleased).ToList();
            var released = allSupervisory.Where(o => o.IsReleased).ToList();
            var acknowledged = released.Where(o => o.IsAcknowledged).ToList();

            vm.AwaitingReleaseObservations = awaiting;
            vm.SupervisoryObservations = allSupervisory;
            vm.AwaitingReleaseCount = awaiting.Count;
            vm.ReleasedSupervisoryCount = released.Count;
            vm.AcknowledgedSupervisoryCount = acknowledged.Count;

            if (hasTeacherRole)
            {
                var teacherList = await _apiClient.GetObservationsAsync(new ObservationFilter { Search = search }, ct);
                vm.TeacherObservations = teacherList;
                vm.TotalTeacherCount = teacherList.Count;
                vm.UnacknowledgedTeacherCount = teacherList.Count(o => !o.IsAcknowledged);
                vm.AcknowledgedTeacherCount = teacherList.Count(o => o.IsAcknowledged);
            }

            vm.ActiveTab = string.IsNullOrWhiteSpace(tab)
                ? (awaiting.Count > 0 ? "awaiting_release" : "released")
                : tab.Trim().ToLowerInvariant();

            ViewBag.Title = "Observations & Release — EduScope";
        }
        else
        {
            var allTeacher = await _apiClient.GetObservationsAsync(
                new ObservationFilter { Search = search }, ct);

            vm.TeacherObservations = allTeacher;
            vm.TotalTeacherCount = allTeacher.Count;
            vm.UnacknowledgedTeacherCount = allTeacher.Count(o => !o.IsAcknowledged);
            vm.AcknowledgedTeacherCount = allTeacher.Count(o => o.IsAcknowledged);
            vm.ActiveTab = string.IsNullOrWhiteSpace(tab) ? "all" : tab.Trim().ToLowerInvariant();

            ViewBag.Title = "My Observations — EduScope";
        }

        return View(vm);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        ViewBag.ActiveModule = "observations";

        var response = await _apiClient.GetObservationDetailAsync(id, ct);
        if (response == null || !response.Success || response.Data == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            ViewBag.Title = "Observation Not Available — EduScope";
            return View("NotFound");
        }

        ViewBag.Title = $"{response.Data.Title} — Observation Feedback";
        ViewBag.SuccessMessage = TempData["SuccessMessage"]?.ToString();
        ViewBag.ErrorMessage = TempData["ErrorMessage"]?.ToString();

        return View(response.Data);
    }

    [HttpPost("{id:guid}/release")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Principal,VicePrincipal,AcademicHead,SeniorCoordinator,HOD,HeadOfDepartment")]
    public async Task<IActionResult> Release(Guid id, [FromForm] string? returnUrl, CancellationToken ct)
    {
        var response = await _apiClient.ReleaseObservationAsync(id, ct);
        bool isAjax = string.Equals(Request.Headers["X-Requested-With"], "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);

        if (response != null && response.Success)
        {
            var msg = "Observation released to teacher.";
            if (isAjax)
                return Ok(new { success = true, message = msg, data = response.Data });

            TempData["SuccessMessage"] = msg;
        }
        else
        {
            var err = response?.Message ?? "Unable to release observation.";
            if (isAjax)
                return BadRequest(new { success = false, message = err });

            TempData["ErrorMessage"] = err;
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index), new { tab = "awaiting_release" });
    }

    [HttpPost("{id:guid}/acknowledge")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Acknowledge(
        Guid id,
        [FromForm] string? reflectionNotes,
        [FromForm] bool confirmRead,
        CancellationToken ct)
    {
        if (!confirmRead)
        {
            TempData["ErrorMessage"] = "Please confirm that you have read this observation and its feedback before acknowledging.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var response = await _apiClient.AcknowledgeObservationAsync(
            id,
            new AcknowledgeObservationRequest { ReflectionNotes = reflectionNotes },
            ct);

        if (response != null && response.Success)
        {
            TempData["SuccessMessage"] = "Thank you. Your acknowledgement has been recorded.";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Unable to record your acknowledgement.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
