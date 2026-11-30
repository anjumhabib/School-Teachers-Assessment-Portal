using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
public class AnalyticsController : Controller
{
    [HttpGet("analytics")]
    [HttpGet("insights")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "insights";
        ViewBag.Title = "Analytics & Performance Insights — EduScope";
        return View();
    }
}
