using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Authorize]
public class CorrectiveActionsController : Controller
{
    [HttpGet("corrective-actions")]
    [HttpGet("actions")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "actions";
        ViewBag.Title = "Corrective Actions & Follow-ups — EduScope";
        return View();
    }
}
