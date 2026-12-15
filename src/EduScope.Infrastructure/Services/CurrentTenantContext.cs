using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EduScope.Infrastructure.Services;

public class CurrentTenantContext : ICurrentTenantContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private Guid? _explicitTenantId;
    private Guid? _explicitSchoolId;
    private Guid? _explicitBranchId;

    private Guid? _cachedResolvedBranchId;
    private bool _branchResolved;
    private bool _supportSessionResolved;
    private SupportSession? _cachedSupportSession;

    public CurrentTenantContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid TenantId
    {
        get
        {
            if (_explicitTenantId.HasValue) return _explicitTenantId.Value;
            var support = ResolveActiveSupportSession();
            if (support != null) return support.TargetTenantId;
            var claim = User?.FindFirst("tenant_id")?.Value;
            if (Guid.TryParse(claim, out var tid)) return tid;
            return Guid.Empty;
        }
    }

    public Guid? SchoolId
    {
        get
        {
            if (_explicitSchoolId.HasValue) return _explicitSchoolId;
            var support = ResolveActiveSupportSession();
            if (support != null) return support.TargetSchoolId;
            var claim = User?.FindFirst("school_id")?.Value;
            if (Guid.TryParse(claim, out var sid)) return sid;
            return null;
        }
    }

    public Guid? SupportSessionId => ResolveActiveSupportSession()?.Id;

    public Guid? ActiveBranchId
    {
        get
        {
            if (_explicitBranchId.HasValue) return _explicitBranchId;
            if (_branchResolved) return _cachedResolvedBranchId;

            _cachedResolvedBranchId = ResolveActiveBranchId();
            _branchResolved = true;
            return _cachedResolvedBranchId;
        }
    }

    private SupportSession? ResolveActiveSupportSession()
    {
        if (_supportSessionResolved) return _cachedSupportSession;
        _supportSessionResolved = true;

        if (!IsPlatformAdmin || !UserId.HasValue)
            return null;

        var db = _httpContextAccessor.HttpContext?.RequestServices.GetService(typeof(EduScopeDbContext)) as EduScopeDbContext;
        if (db == null)
            return null;

        var uid = UserId.Value;
        var now = DateTime.UtcNow;

        var isStillPlatformAdmin = db.Users.AsNoTracking()
            .Any(u => u.Id == uid && u.IsPlatformAdmin && u.IsActive);
        if (!isStillPlatformAdmin)
            return null;

        var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Support-Session"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(header))
        {
            if (!Guid.TryParse(header, out var sessionId) || sessionId == Guid.Empty)
                return null;

            _cachedSupportSession = db.SupportSessions.AsNoTracking()
                .FirstOrDefault(s =>
                    s.Id == sessionId &&
                    s.PlatformAdminUserId == uid &&
                    s.Status == SupportSessionStatus.Active &&
                    s.ExpiresAtUtc > now);

            return _cachedSupportSession;
        }

        // If X-Support-Session is omitted, still bind to any active unexpired SupportSession
        // owned by this PlatformAdmin so ReadOnly mode cannot be bypassed by omitting the header.
        _cachedSupportSession = db.SupportSessions.AsNoTracking()
            .Where(s =>
                s.PlatformAdminUserId == uid &&
                s.Status == SupportSessionStatus.Active &&
                s.ExpiresAtUtc > now)
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefault();

        return _cachedSupportSession;
    }

    private Guid? ResolveActiveBranchId()
    {
        var support = ResolveActiveSupportSession();
        if (support != null)
        {
            var headerBranch = _httpContextAccessor.HttpContext?.Request.Headers["X-Branch-Context"].FirstOrDefault();
            if (Guid.TryParse(headerBranch, out var requestedBranchId))
            {
                var db = _httpContextAccessor.HttpContext?.RequestServices.GetService(typeof(EduScopeDbContext)) as EduScopeDbContext;
                if (db != null && db.Branches.IgnoreQueryFilters().AsNoTracking().Any(b =>
                        b.Id == requestedBranchId &&
                        b.TenantId == support.TargetTenantId &&
                        (!support.TargetSchoolId.HasValue || b.SchoolId == support.TargetSchoolId.Value) &&
                        !b.IsDeleted))
                {
                    return requestedBranchId;
                }
            }
            return support.TargetBranchId;
        }

        var claim = User?.FindFirst("branch_id")?.Value;
        Guid? claimBranchId = Guid.TryParse(claim, out var cbid) ? cbid : null;

        var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Branch-Context"].FirstOrDefault();
        if (Guid.TryParse(header, out var headerBranchId))
        {
            // If the header matches the user's primary assigned branch claim, it is valid immediately
            if (claimBranchId.HasValue && headerBranchId == claimBranchId.Value)
            {
                return headerBranchId;
            }

            // PlatformAdmin can switch to any branch
            if (IsPlatformAdmin)
            {
                return headerBranchId;
            }

            // Verify header branch belongs to user's TenantId and authorized role scope
            var currentTenantId = TenantId;
            if (currentTenantId != Guid.Empty)
            {
                var db = _httpContextAccessor.HttpContext?.RequestServices.GetService(typeof(EduScopeDbContext)) as EduScopeDbContext;
                if (db != null)
                {
                    var branch = db.Branches.IgnoreQueryFilters().FirstOrDefault(b => b.Id == headerBranchId && b.TenantId == currentTenantId);
                    if (branch != null)
                    {
                        // Branch belongs to this organization
                        // Organization Owner can access all branches in their organization
                        if (HasRole(SystemRole.Owner))
                        {
                            return headerBranchId;
                        }

                        // Principal can access all branches in their school
                        if (HasRole(SystemRole.Principal) && SchoolId.HasValue && branch.SchoolId == SchoolId.Value)
                        {
                            return headerBranchId;
                        }

                        // For Coordinator, Teacher, etc., verify explicit scope grant within user's school (if school-scoped)
                        if (SchoolId.HasValue && branch.SchoolId != SchoolId.Value)
                        {
                            return claimBranchId;
                        }

                        var uid = UserId;
                        if (uid.HasValue)
                        {
                            var hasGrant = db.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                                g.UserId == uid.Value &&
                                g.BranchId == headerBranchId &&
                                g.IsActive &&
                                (g.SchoolId == Guid.Empty || g.SchoolId == branch.SchoolId));
                            if (hasGrant)
                            {
                                return headerBranchId;
                            }
                        }
                    }
                }
            }

            // Spoofed or unauthorized branch header: reject and fallback to authentic claim branch
            return claimBranchId;
        }

        return claimBranchId;
    }

    public Guid? UserId
    {
        get
        {
            var claim = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (Guid.TryParse(claim, out var uid)) return uid;
            return null;
        }
    }

    public string? UserEmail => User?.FindFirst(ClaimTypes.Email)?.Value;

    public bool IsPlatformAdmin
    {
        get
        {
            var flag = User?.FindFirst("is_platform_admin")?.Value;
            if (bool.TryParse(flag, out var isAdmin) && isAdmin) return true;
            return User?.IsInRole("PlatformAdmin") ?? false;
        }
    }

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool HasRole(SystemRole role)
    {
        return User?.IsInRole(role.ToString()) ?? false;
    }

    public void SetExplicitContext(Guid tenantId, Guid? schoolId, Guid? branchId)
    {
        _explicitTenantId = tenantId;
        _explicitSchoolId = schoolId;
        _explicitBranchId = branchId;
        _branchResolved = false;
        _cachedResolvedBranchId = null;
    }
}
