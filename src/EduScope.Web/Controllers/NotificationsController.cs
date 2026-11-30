using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("notifications")]
[Authorize]
public class NotificationsController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "notifications";
        ViewBag.Title = "Notifications & Alerts — EduScope";
        return View();
    }
}
