using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Notifications;
using EduScope.Domain.Entities.Notifications;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services.Notifications;

public sealed class NotificationService : INotificationService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;

    public NotificationService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    public async Task<NotificationSummaryDto> GetMySummaryAsync(int take = 8, CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        if (!userId.HasValue)
            return new NotificationSummaryDto();

        int boundedTake = Math.Clamp(take, 1, 20);
        var baseQuery = BuildScopedQuery(userId.Value);
        var timeZoneId = await ResolveUserTimeZoneAsync(ct);

        int unreadCount = await baseQuery.CountAsync(n => !n.IsRead, ct);
        var items = await baseQuery
            .OrderByDescending(n => n.CreatedAtUtc)
            .ThenByDescending(n => n.Id)
            .Take(boundedTake)
            .ToListAsync(ct);

        var utcNow = DateTime.UtcNow;
        return new NotificationSummaryDto
        {
            UnreadCount = unreadCount,
            Recent = items.Select(n => MapToDto(n, timeZoneId, utcNow)).ToList()
        };
    }

    public async Task<int> GetMyUnreadCountAsync(CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        if (!userId.HasValue)
            return 0;

        return await BuildScopedQuery(userId.Value).CountAsync(n => !n.IsRead, ct);
    }

    public async Task<NotificationListResponse> GetMyNotificationsAsync(
        string filter = "all",
        int page = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        var normalizedFilter = NormalizeFilter(filter);
        int safePage = Math.Max(1, page);
        int safePageSize = Math.Clamp(pageSize, 1, 50);

        if (!userId.HasValue)
        {
            return new NotificationListResponse
            {
                Filter = normalizedFilter,
                Page = safePage,
                PageSize = safePageSize,
                TotalPages = 1
            };
        }

        var baseQuery = BuildScopedQuery(userId.Value);
        int unreadCount = await baseQuery.CountAsync(n => !n.IsRead, ct);

        var filteredQuery = normalizedFilter switch
        {
            "unread" => baseQuery.Where(n => !n.IsRead),
            "read" => baseQuery.Where(n => n.IsRead),
            _ => baseQuery
        };

        int totalCount = await filteredQuery.CountAsync(ct);
        int totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
        if (safePage > totalPages)
            safePage = totalPages;

        var items = await filteredQuery
            .OrderByDescending(n => n.CreatedAtUtc)
            .ThenByDescending(n => n.Id)
            .Skip((safePage - 1) * safePageSize)
            .Take(safePageSize)
            .ToListAsync(ct);

        var timeZoneId = await ResolveUserTimeZoneAsync(ct);
        var utcNow = DateTime.UtcNow;

        return new NotificationListResponse
        {
            Items = items.Select(n => MapToDto(n, timeZoneId, utcNow)).ToList(),
            TotalCount = totalCount,
            UnreadCount = unreadCount,
            Page = safePage,
            PageSize = safePageSize,
            TotalPages = totalPages,
            Filter = normalizedFilter
        };
    }

    public async Task<MarkNotificationReadResponse?> MarkAsReadAsync(Guid notificationId, CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        if (!userId.HasValue || notificationId == Guid.Empty)
            return null;

        var entity = await BuildWritableQuery(userId.Value)
            .FirstOrDefaultAsync(n => n.Id == notificationId, ct);

        if (entity == null)
            return null;

        if (!entity.IsRead)
        {
            entity.IsRead = true;
            entity.ReadAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
        }

        int unreadCount = await BuildScopedQuery(userId.Value).CountAsync(n => !n.IsRead, ct);
        return new MarkNotificationReadResponse
        {
            NotificationId = entity.Id,
            IsRead = entity.IsRead,
            ReadAtUtc = entity.ReadAtUtc,
            UnreadCount = unreadCount
        };
    }

    public async Task<MarkAllNotificationsReadResponse> MarkAllAsReadAsync(CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        if (!userId.HasValue)
            return new MarkAllNotificationsReadResponse();

        var unreadItems = await BuildWritableQuery(userId.Value)
            .Where(n => !n.IsRead)
            .ToListAsync(ct);

        if (unreadItems.Count == 0)
        {
            return new MarkAllNotificationsReadResponse
            {
                MarkedCount = 0,
                UnreadCount = 0
            };
        }

        var now = DateTime.UtcNow;
        foreach (var item in unreadItems)
        {
            item.IsRead = true;
            item.ReadAtUtc = now;
        }

        await _context.SaveChangesAsync(ct);

        return new MarkAllNotificationsReadResponse
        {
            MarkedCount = unreadItems.Count,
            UnreadCount = 0
        };
    }

    public async Task<NotificationOpenResolutionDto> ResolveAuthorizedDestinationAsync(Guid notificationId, CancellationToken ct = default)
    {
        var userId = GetRequiredUserId();
        if (!userId.HasValue || notificationId == Guid.Empty)
        {
            return new NotificationOpenResolutionDto { Found = false, Authorized = false };
        }

        var entity = await BuildWritableQuery(userId.Value)
            .FirstOrDefaultAsync(n => n.Id == notificationId, ct);

        if (entity == null)
        {
            return new NotificationOpenResolutionDto { Found = false, Authorized = false };
        }

        // Verify user account is still active
        bool isUserActive = await _context.Users
            .AsNoTracking()
            .AnyAsync(u => u.Id == userId.Value && u.IsActive, ct);

        if (!isUserActive)
        {
            return new NotificationOpenResolutionDto
            {
                Found = true,
                Authorized = false,
                DestinationUrl = "/auth/access-denied",
                DeniedReason = "Your account is inactive."
            };
        }

        bool authorized = await ReauthorizeTargetRecordAsync(entity, userId.Value, ct);
        if (!authorized)
        {
            return new NotificationOpenResolutionDto
            {
                Found = true,
                Authorized = false,
                DestinationUrl = "/auth/access-denied",
                DeniedReason = "You no longer have permission to view this record."
            };
        }

        if (!entity.IsRead)
        {
            entity.IsRead = true;
            entity.ReadAtUtc = DateTime.UtcNow;
            await _context.SaveChangesAsync(ct);
        }

        return new NotificationOpenResolutionDto
        {
            Found = true,
            Authorized = true,
            DestinationUrl = NotificationFormattingHelper.SanitizeDestinationPath(entity.DestinationUrl)
        };
    }

    private async Task<bool> ReauthorizeTargetRecordAsync(Notification entity, Guid userId, CancellationToken ct)
    {
        if (!entity.RelatedEntityId.HasValue || string.IsNullOrWhiteSpace(entity.RelatedEntityType))
            return true;

        var entityId = entity.RelatedEntityId.Value;

        switch (entity.RelatedEntityType)
        {
            case "AssessmentInstance":
            {
                var inst = await _context.AssessmentInstances
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .Include(a => a.TaskOccurrence)
                    .FirstOrDefaultAsync(a => a.Id == entityId && !a.IsDeleted, ct);

                if (inst == null || inst.TenantId != entity.TenantId)
                    return false;

                if (!await HasCurrentSchoolBranchScopeAsync(inst.TenantId, inst.SchoolId, inst.BranchId, userId, ct))
                    return false;

                if (!ReviewEligibilityHelper.CanReadAssessmentInstance(inst, _tenantContext))
                {
                    // Allow legitimate same-school cross-branch explicit grant for assigned evaluator
                    bool isAssignedEval = inst.EvaluatorUserId == userId ||
                                          (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == userId);
                    bool isSelfTeacher = ReviewEligibilityHelper.IsObservedTeacherSelf(inst, _tenantContext);
                    if (!isAssignedEval || isSelfTeacher || !await HasExplicitBranchGrantAsync(userId, inst.TenantId, inst.SchoolId, inst.BranchId, ct))
                        return false;
                }

                if (entity.Type == NotificationType.ReviewAwaitingAction)
                {
                    var eval = ReviewEligibilityHelper.Evaluate(inst, _tenantContext);
                    if (!eval.HasSupervisoryAuthority)
                        return false;
                }

                return true;
            }

            case "TaskOccurrence":
            {
                var occ = await _context.TaskOccurrences
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.Id == entityId && !o.IsDeleted, ct);

                if (occ == null || occ.TenantId != entity.TenantId)
                    return false;

                if (!await HasCurrentSchoolBranchScopeAsync(occ.TenantId, occ.SchoolId, occ.BranchId, userId, ct))
                    return false;

                if (occ.AssigneeUserId == userId)
                {
                    return _tenantContext.HasRole(SystemRole.Coordinator) ||
                           _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                           _tenantContext.HasRole(SystemRole.HOD) ||
                           _tenantContext.HasRole(SystemRole.Principal) ||
                           _tenantContext.HasRole(SystemRole.AcademicHead);
                }

                return _tenantContext.HasRole(SystemRole.Principal) ||
                       _tenantContext.HasRole(SystemRole.AcademicHead) ||
                       _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                       _tenantContext.HasRole(SystemRole.HOD) ||
                       _tenantContext.HasRole(SystemRole.Owner);
            }

            case "CorrectiveAction":
            {
                var action = await _context.CorrectiveActions
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == entityId && !c.IsDeleted, ct);

                if (action == null || action.TenantId != entity.TenantId)
                    return false;

                if (!await HasCurrentSchoolBranchScopeAsync(action.TenantId, action.SchoolId, action.BranchId, userId, ct))
                    return false;

                if (action.AssignedToUserId == userId || action.CreatedByUserId == userId)
                    return true;

                if (_tenantContext.HasRole(SystemRole.Owner) &&
                    (!_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == action.SchoolId))
                    return true;

                if ((_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead) || _tenantContext.HasRole(SystemRole.SchoolAdmin)) &&
                    _tenantContext.SchoolId.HasValue && _tenantContext.SchoolId.Value == action.SchoolId)
                    return true;

                if ((_tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD)) &&
                    _tenantContext.ActiveBranchId.HasValue && _tenantContext.ActiveBranchId.Value == action.BranchId)
                    return true;

                return false;
            }

            default:
                return true;
        }
    }

    private Guid? GetRequiredUserId()
    {
        if (!_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return null;
        return _tenantContext.UserId.Value;
    }

    private IQueryable<Notification> BuildScopedQuery(Guid userId)
        => BuildWritableQuery(userId).AsNoTracking();

    private IQueryable<Notification> BuildWritableQuery(Guid userId)
    {
        var query = _context.Notifications
            .IgnoreQueryFilters()
            .Where(n => !n.IsDeleted && n.RecipientUserId == userId);

        // Enforce strict tenant isolation even for PlatformAdmin
        if (_tenantContext.IsPlatformAdmin)
        {
            if (_tenantContext.TenantId != Guid.Empty)
                query = query.Where(n => n.TenantId == _tenantContext.TenantId);
            if (_tenantContext.SchoolId.HasValue)
                query = query.Where(n => n.SchoolId == _tenantContext.SchoolId.Value);
            return query;
        }

        if (_tenantContext.TenantId == Guid.Empty)
            return query.Where(_ => false);

        query = query.Where(n => n.TenantId == _tenantContext.TenantId);

        // Enforce current school boundary
        if (_tenantContext.HasRole(SystemRole.Owner))
        {
            if (_tenantContext.SchoolId.HasValue)
                query = query.Where(n => n.SchoolId == _tenantContext.SchoolId.Value);
            return query;
        }

        if (!_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == Guid.Empty)
            return query.Where(_ => false);

        var currentSchoolId = _tenantContext.SchoolId.Value;
        query = query.Where(n => n.SchoolId == currentSchoolId);

        // School-level roles can access all branches within their authorized school
        if (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead))
            return query;

        // Branch-scoped roles: enforce active branch or explicit active same-school UserScopeGrant
        if (!_tenantContext.ActiveBranchId.HasValue || _tenantContext.ActiveBranchId.Value == Guid.Empty)
            return query.Where(_ => false);

        var currentBranchId = _tenantContext.ActiveBranchId.Value;
        var nowUtc = DateTime.UtcNow;

        query = query.Where(n =>
            n.BranchId == currentBranchId ||
            _context.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                !g.IsDeleted &&
                g.IsActive &&
                g.UserId == userId &&
                g.TenantId == _tenantContext.TenantId &&
                g.SchoolId == currentSchoolId &&
                g.BranchId == n.BranchId &&
                (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc)));

        return query;
    }

    private async Task<bool> HasCurrentSchoolBranchScopeAsync(Guid tenantId, Guid schoolId, Guid branchId, Guid userId, CancellationToken ct)
    {
        if (_tenantContext.IsPlatformAdmin)
            return _tenantContext.TenantId == Guid.Empty || tenantId == _tenantContext.TenantId;

        if (_tenantContext.TenantId == Guid.Empty || tenantId != _tenantContext.TenantId)
            return false;

        if (_tenantContext.HasRole(SystemRole.Owner))
            return !_tenantContext.SchoolId.HasValue || schoolId == _tenantContext.SchoolId.Value;

        if (!_tenantContext.SchoolId.HasValue || schoolId != _tenantContext.SchoolId.Value)
            return false;

        if (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead))
            return true;

        if (_tenantContext.ActiveBranchId.HasValue && branchId == _tenantContext.ActiveBranchId.Value)
            return true;

        return await HasExplicitBranchGrantAsync(userId, tenantId, schoolId, branchId, ct);
    }

    private async Task<bool> HasExplicitBranchGrantAsync(Guid userId, Guid tenantId, Guid schoolId, Guid branchId, CancellationToken ct)
    {
        var nowUtc = DateTime.UtcNow;
        return await _context.UserScopeGrants.IgnoreQueryFilters()
            .AsNoTracking()
            .AnyAsync(g =>
                !g.IsDeleted &&
                g.IsActive &&
                g.UserId == userId &&
                g.TenantId == tenantId &&
                g.SchoolId == schoolId &&
                g.BranchId == branchId &&
                (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc), ct);
    }

    private async Task<string?> ResolveUserTimeZoneAsync(CancellationToken ct)
    {
        if (_tenantContext.ActiveBranchId.HasValue && _tenantContext.ActiveBranchId.Value != Guid.Empty)
        {
            var branchTz = await _context.Branches
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.Id == _tenantContext.ActiveBranchId.Value && !b.IsDeleted)
                .Select(b => b.TimeZoneId)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(branchTz))
                return branchTz;
        }

        if (_tenantContext.TenantId != Guid.Empty)
        {
            var tenantTz = await _context.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(t => t.Id == _tenantContext.TenantId && !t.IsDeleted)
                .Select(t => t.TimeZoneId)
                .FirstOrDefaultAsync(ct);

            if (!string.IsNullOrWhiteSpace(tenantTz))
                return tenantTz;
        }

        return SchoolDateTimeHelper.DefaultTimeZoneId;
    }

    private static string NormalizeFilter(string? filter) => filter?.Trim().ToLowerInvariant() switch
    {
        "unread" => "unread",
        "read" => "read",
        _ => "all"
    };

    private static NotificationDto MapToDto(Notification n, string? timeZoneId, DateTime utcNow) => new()
    {
        Id = n.Id,
        Type = n.Type,
        CategoryLabel = NotificationFormattingHelper.GetCategoryLabel(n.Type),
        Icon = NotificationFormattingHelper.GetIcon(n.Type),
        Title = n.Title,
        Message = n.Message,
        RelatedEntityType = n.RelatedEntityType,
        RelatedEntityId = n.RelatedEntityId,
        OpenUrl = $"/notifications/{n.Id}/open",
        IsRead = n.IsRead,
        CreatedAtUtc = n.CreatedAtUtc,
        CreatedAtLocalDisplay = NotificationFormattingHelper.FormatLocalTimestamp(n.CreatedAtUtc, timeZoneId, utcNow),
        RelativeTimeDisplay = NotificationFormattingHelper.FormatRelativeTime(n.CreatedAtUtc, utcNow),
        ReadAtUtc = n.ReadAtUtc
    };
}
