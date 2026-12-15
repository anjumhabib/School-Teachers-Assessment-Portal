using EduScope.Contracts.Common;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[ApiController]
[Route("api/v1/[controller]")]
public class HealthController : ControllerBase
{
    private readonly IWebHostEnvironment _environment;

    public HealthController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet]
    public IActionResult Get()
    {
        return Ok(ApiResponse<object>.Ok(new
        {
            status = "Healthy",
            version = "1.0.0",
            environment = _environment.IsDevelopment() ? _environment.EnvironmentName : null,
            timestamp = DateTime.UtcNow
        }, "EduScope API is online and operational."));
    }
}
