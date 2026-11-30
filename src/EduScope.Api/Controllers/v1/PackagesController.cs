using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Packages;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class PackagesController : ControllerBase
{
    private readonly IPackageService _packageService;

    public PackagesController(IPackageService packageService)
    {
        _packageService = packageService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPackages([FromQuery] bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var packages = await _packageService.GetPackagesAsync(includeInactive, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<PackageDto>>.Ok(packages));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetPackageById(Guid id, CancellationToken cancellationToken = default)
    {
        var package = await _packageService.GetPackageByIdAsync(id, cancellationToken);
        if (package == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Package with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<PackageDto>.Ok(package));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> CreatePackage([FromBody] CreatePackageRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var package = await _packageService.CreatePackageAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetPackageById), new { id = package.Id }, ApiResponse<PackageDto>.Ok(package, "Package created successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/versions")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> CreatePackageVersion(Guid id, [FromBody] CreatePackageVersionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var version = await _packageService.CreatePackageVersionAsync(id, request, cancellationToken);
            return Ok(ApiResponse<PackageVersionDto>.Ok(version, "Package version created successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPost("{id}/versions/{versionId}/publish")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> PublishPackageVersion(Guid id, Guid versionId, CancellationToken cancellationToken)
    {
        var result = await _packageService.PublishPackageVersionAsync(id, versionId, cancellationToken);
        if (!result)
        {
            return NotFound(ApiResponse<object>.Fail($"Package version with ID '{versionId}' was not found."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Package version published successfully."));
    }
}
