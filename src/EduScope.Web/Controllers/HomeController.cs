using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using EduScope.Web.Models;
using EduScope.Web.Services;

namespace EduScope.Web.Controllers;

public class HomeController : Controller
{
    private readonly ILandingPageService _landingPageService;

    public HomeController(ILandingPageService landingPageService)
    {
        _landingPageService = landingPageService;
    }

    [HttpGet("")]
    [HttpGet("home")]
    public IActionResult Index()
    {
        var targetUrl = _landingPageService.GetLandingPage(User);
        return Redirect(targetUrl);
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
