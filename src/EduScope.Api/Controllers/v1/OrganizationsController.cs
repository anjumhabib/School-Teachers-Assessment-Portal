using EduScope.Application.Common.Exceptions;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Subscriptions;
using EduScope.Contracts.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class OrganizationsController : ControllerBase
{
    private readonly ITenantService _tenantService;
    private readonly IFeatureEntitlementService _entitlementService;
    private readonly ICurrentTenantContext _tenantContext;

    public OrganizationsController(
        ITenantService tenantService,
        IFeatureEntitlementService entitlementService,
        ICurrentTenantContext tenantContext)
    {
        _tenantService = tenantService;
        _entitlementService = entitlementService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetOrganizations(CancellationToken cancellationToken)
    {
        var organizations = await _tenantService.GetOrganizationsAsync(cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<OrganizationDto>>.Ok(organizations));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetOrganizationById(Guid id, CancellationToken cancellationToken)
    {
        var org = await _tenantService.GetOrganizationByIdAsync(id, cancellationToken);
        if (org == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Organization with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<OrganizationDetailDto>.Ok(org));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> CreateOrganization([FromBody] CreateOrganizationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var created = await _tenantService.CreateOrganizationAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetOrganizationById), new { id = created.Id }, ApiResponse<OrganizationDto>.Ok(created, "Organization created successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "PlatformAdmin,Owner")]
    public async Task<IActionResult> UpdateOrganization(Guid id, [FromBody] UpdateOrganizationRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var updated = await _tenantService.UpdateOrganizationAsync(id, request, cancellationToken);
            if (updated == null)
            {
                return NotFound(ApiResponse<object>.Fail($"Organization with ID '{id}' was not found."));
            }

            return Ok(ApiResponse<OrganizationDto>.Ok(updated, "Organization updated successfully."));
        }
        catch (UnauthorizedAccessException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}/status")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> UpdateTenantStatus(Guid id, [FromBody] UpdateTenantStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _tenantService.UpdateTenantStatusAsync(id, request, cancellationToken);
        if (!result)
        {
            return NotFound(ApiResponse<object>.Fail($"Organization with ID '{id}' was not found or invalid status provided."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Organization status updated successfully."));
    }

    [HttpGet("{id}/usage")]
    public async Task<IActionResult> GetOrganizationUsage(Guid id, CancellationToken cancellationToken)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != id)
        {
            return NotFound(ApiResponse<object>.Fail("Access denied."));
        }

        var usage = await _entitlementService.GetCurrentUsageAsync(id, cancellationToken);
        return Ok(ApiResponse<TenantUsageDto>.Ok(usage));
    }
}
