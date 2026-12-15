using EduScope.Contracts.Audit;
using EduScope.Web.Models;
using EduScope.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("audit")]
[Authorize(Roles = "PlatformAdmin,Owner,Principal,AcademicHead,SchoolAdmin,SeniorCoordinator,ManagementViewer")]
public class AuditController : Controller
{
    private readonly IEduScopeApiClient _apiClient;

    public AuditController(IEduScopeApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] AuditFilterRequest filter, CancellationToken ct)
    {
        ViewBag.ActiveModule = "audit";
        ViewBag.Title = "Audit History — EduScope";

        if (filter.DateFrom.HasValue && filter.DateTo.HasValue && filter.DateFrom.Value.Date > filter.DateTo.Value.Date)
        {
            var optsOnly = await _apiClient.GetAuditFilterOptionsAsync(ct);
            return View(new AuditHistoryViewModel
            {
                Filter = filter,
                Options = optsOnly?.Data,
                ErrorMessage = "From Date cannot be later than To Date."
            });
        }

        var logsTask = _apiClient.GetAuditLogsAsync(filter, ct);
        var optionsTask = _apiClient.GetAuditFilterOptionsAsync(ct);
        await Task.WhenAll(logsTask, optionsTask);

        var logsResp = logsTask.Result;
        var optionsResp = optionsTask.Result;

        return View(new AuditHistoryViewModel
        {
            Filter = filter,
            PageData = logsResp?.Success == true ? logsResp.Data : null,
            Options = optionsResp?.Success == true ? optionsResp.Data : null,
            ErrorMessage = logsResp == null || !logsResp.Success
                ? (logsResp?.Message ?? "Unable to load audit history right now.")
                : null
        });
    }
}
