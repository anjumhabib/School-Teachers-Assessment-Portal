using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Web.Controllers;

[Route("observations")]
[Authorize]
public class ObservationsController : Controller
{
    [HttpGet("")]
    public IActionResult Index()
    {
        ViewBag.ActiveModule = "observations";
        ViewBag.Title = "Teacher Released Observations — EduScope";
        return View();
    }
}
