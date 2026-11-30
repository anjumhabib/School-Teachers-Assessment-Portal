using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("calendar")]
[Authorize]
public class CalendarController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public CalendarController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery] DateTime? start,
        [FromQuery] DateTime? end,
        [FromQuery] Guid? branchId,
        [FromQuery] Guid? assigneeId,
        CancellationToken ct)
    {
        ViewBag.ActiveModule = "calendar";
        ViewBag.Title = "Academic Assessment Planner — EduScope";

        var today = DateTime.UtcNow.Date;
        var startDate = start ?? today.AddDays(-2);
        var endDate = end ?? today.AddDays(4);

        if (endDate < startDate)
            endDate = startDate.AddDays(6);

        var totalDays = (int)(endDate.Date - startDate.Date).TotalDays + 1;
        if (totalDays > 31) totalDays = 31; // Clamp to max 1 month

        var days = Enumerable.Range(0, totalDays)
            .Select(i => startDate.Date.AddDays(i))
            .ToList();

        var events = await _apiClient.GetPlannerScheduleAsync(startDate, endDate, branchId, assigneeId, ct);

        var vm = new CalendarViewModel
        {
            StartDate = startDate,
            EndDate = endDate,
            Days = days,
            Events = events,
            SuccessMessage = TempData["SuccessMessage"]?.ToString(),
            ErrorMessage = TempData["ErrorMessage"]?.ToString()
        };

        return View(vm);
    }

    [HttpPost("generate-due")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateDue([FromForm] int? horizonDays, CancellationToken ct)
    {
        var req = new EduScope.Contracts.Tasks.GenerateDueOccurrencesRequest
        {
            UpToDate = DateTime.UtcNow.Date.AddDays(horizonDays ?? 14)
        };
        var response = await _apiClient.GenerateDueOccurrencesAsync(req, ct);
        if (response != null && response.Success)
        {
            var res = response.Data;
            TempData["SuccessMessage"] = $"Generated {res?.GeneratedCount ?? 0} new occurrence(s) in Academic Planner ({res?.SkippedExistingCount ?? 0} existing skipped).";
        }
        else
        {
            TempData["ErrorMessage"] = response?.Message ?? "Failed to generate occurrences.";
        }

        return RedirectToAction(nameof(Index));
    }
}
