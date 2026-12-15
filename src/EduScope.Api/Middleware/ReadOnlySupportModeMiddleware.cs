using System.Text.Json;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Common;
using EduScope.Domain.Entities.Audit;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Api.Middleware;

/// <summary>
/// Enforces authoritative server-side read-only support mode for PlatformAdmin support sessions.
/// Rejects invalid/expired X-Support-Session headers (fail-closed) and blocks all tenant-scoped
/// mutations while a ReadOnly support session is active.
/// </summary>
public sealed class ReadOnlySupportModeMiddleware
{
    private readonly RequestDelegate _next;

    public ReadOnlySupportModeMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ICurrentTenantContext tenantContext,
        EduScopeDbContext dbContext,
        IAuditService auditService)
    {
        if (context.User.Identity?.IsAuthenticated == true && tenantContext.IsPlatformAdmin)
        {
            // 1. Fail-closed if an explicit X-Support-Session header was supplied but failed validation
            if (context.Request.Headers.TryGetValue("X-Support-Session", out var rawHeader) &&
                !string.IsNullOrWhiteSpace(rawHeader))
            {
                if (!Guid.TryParse(rawHeader.FirstOrDefault(), out var headerSessionId) ||
                    !tenantContext.SupportSessionId.HasValue ||
                    tenantContext.SupportSessionId.Value != headerSessionId)
                {
                    await WriteForbiddenAsync(context, "Invalid, expired, or unauthorized support session.");
                    return;
                }
            }

            // 2. Enforce ReadOnly mode when an active SupportSession is in effect
            if (tenantContext.SupportSessionId.HasValue)
            {
                var uid = tenantContext.UserId ?? Guid.Empty;
                var now = DateTime.UtcNow;
                var session = await dbContext.SupportSessions.AsNoTracking()
                    .FirstOrDefaultAsync(s =>
                        s.Id == tenantContext.SupportSessionId.Value &&
                        s.PlatformAdminUserId == uid &&
                        s.Status == SupportSessionStatus.Active &&
                        s.ExpiresAtUtc > now,
                        context.RequestAborted);

                if (session == null)
                {
                    await WriteForbiddenAsync(context, "Support session is no longer active.");
                    return;
                }

                if (session.AccessMode == SupportAccessMode.ReadOnly &&
                    !HttpMethods.IsGet(context.Request.Method) &&
                    !HttpMethods.IsHead(context.Request.Method) &&
                    !HttpMethods.IsOptions(context.Request.Method) &&
                    !IsAllowedSupportLifecycleEndpoint(context.Request.Path))
                {
                    await auditService.RecordStandaloneAsync(new AuditEntryRequest
                    {
                        TenantId = session.TargetTenantId,
                        SchoolId = session.TargetSchoolId,
                        BranchId = session.TargetBranchId,
                        UserId = uid,
                        UserEmail = tenantContext.UserEmail,
                        ActorRole = "PlatformAdmin",
                        Action = "SupportAccess.MutationDenied",
                        Category = "SupportAccess",
                        EntityType = "HttpRequest",
                        EntityId = context.Request.Path.Value,
                        Outcome = "Denied",
                        Summary = $"Blocked {context.Request.Method} {context.Request.Path.Value} during read-only support session.",
                        NewValues = new { Method = context.Request.Method, Path = context.Request.Path.Value },
                        SupportSessionId = session.Id
                    }, context.RequestAborted);

                    await WriteForbiddenAsync(context, "Read-only support mode is active. Tenant mutations are prohibited during support sessions.");
                    return;
                }
            }
        }

        try
        {
            await _next(context);
        }
        catch (UnauthorizedAccessException ex) when (tenantContext.SupportSessionId.HasValue && !context.Response.HasStarted)
        {
            await WriteForbiddenAsync(context, ex.Message);
        }
    }

    private static bool IsAllowedSupportLifecycleEndpoint(PathString path)
    {
        var p = path.Value ?? string.Empty;
        if (p.Equals("/api/v1/support-access/sessions", StringComparison.OrdinalIgnoreCase))
            return true;

        if (p.StartsWith("/api/v1/support-access/sessions/", StringComparison.OrdinalIgnoreCase) &&
            p.EndsWith("/end", StringComparison.OrdinalIgnoreCase))
            return true;

        if (p.Equals("/api/v1/auth/logout", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }

    private static async Task WriteForbiddenAsync(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/json";
        var payload = ApiResponse<object>.Fail(message);
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}
