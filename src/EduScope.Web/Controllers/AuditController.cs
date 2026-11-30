using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("audit")]
[Authorize]
public class AuditController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "audit";
        ViewBag.Title = "Audit Trail & Compliance Log — EduScope";
        return View();
    }
}
