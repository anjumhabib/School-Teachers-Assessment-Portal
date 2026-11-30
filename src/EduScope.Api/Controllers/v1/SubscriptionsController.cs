using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Contracts.Subscriptions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EduScope.Api.Controllers.v1;

[Authorize]
[ApiController]
[Route("api/v1/[controller]")]
public class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;
    private readonly ICurrentTenantContext _tenantContext;

    public SubscriptionsController(
        ISubscriptionService subscriptionService,
        ICurrentTenantContext tenantContext)
    {
        _subscriptionService = subscriptionService;
        _tenantContext = tenantContext;
    }

    [HttpGet]
    public async Task<IActionResult> GetSubscriptions([FromQuery] Guid? tenantId, CancellationToken cancellationToken)
    {
        var subs = await _subscriptionService.GetSubscriptionsAsync(tenantId, cancellationToken);
        return Ok(ApiResponse<IReadOnlyList<SubscriptionDto>>.Ok(subs));
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetSubscriptionById(Guid id, CancellationToken cancellationToken)
    {
        var sub = await _subscriptionService.GetSubscriptionByIdAsync(id, cancellationToken);
        if (sub == null)
        {
            return NotFound(ApiResponse<object>.Fail($"Subscription with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<SubscriptionDto>.Ok(sub));
    }

    [HttpGet("current")]
    public async Task<IActionResult> GetCurrentSubscription(CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty)
        {
            return NotFound(ApiResponse<object>.Fail("No active tenant context."));
        }

        var sub = await _subscriptionService.GetActiveSubscriptionForTenantAsync(tenantId, cancellationToken);
        if (sub == null)
        {
            return NotFound(ApiResponse<object>.Fail("No active subscription found for tenant."));
        }

        return Ok(ApiResponse<SubscriptionDto>.Ok(sub));
    }

    [HttpPost]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> AssignSubscription([FromBody] AssignSubscriptionRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var sub = await _subscriptionService.AssignSubscriptionAsync(request, cancellationToken);
            return CreatedAtAction(nameof(GetSubscriptionById), new { id = sub.Id }, ApiResponse<SubscriptionDto>.Ok(sub, "Subscription assigned successfully."));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message));
        }
    }

    [HttpPut("{id}/status")]
    [Authorize(Roles = "PlatformAdmin")]
    public async Task<IActionResult> UpdateSubscriptionStatus(Guid id, [FromBody] UpdateSubscriptionStatusRequest request, CancellationToken cancellationToken)
    {
        var result = await _subscriptionService.UpdateSubscriptionStatusAsync(id, request, cancellationToken);
        if (!result)
        {
            return NotFound(ApiResponse<object>.Fail($"Subscription with ID '{id}' was not found."));
        }

        return Ok(ApiResponse<bool>.Ok(true, "Subscription status updated successfully."));
    }
}
