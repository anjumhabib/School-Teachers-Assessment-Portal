using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("reports")]
[Authorize]
public class ReportsController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "reports";
        ViewBag.Title = "Reports & Official Documents — EduScope";
        return View();
    }
}
