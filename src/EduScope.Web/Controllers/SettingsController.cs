using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("settings")]
[Authorize]
public class SettingsController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "settings";
        ViewBag.Title = "System & School Settings — EduScope";
        return View();
    }
}
