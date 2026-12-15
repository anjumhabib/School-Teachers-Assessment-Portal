using System.Security.Claims;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Audit;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class AuditService : IAuditService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    private static readonly SystemRole[] AuditViewerRoles =
    {
        SystemRole.PlatformAdmin,
        SystemRole.Owner,
        SystemRole.Principal,
        SystemRole.AcademicHead,
        SystemRole.SchoolAdmin,
        SystemRole.SeniorCoordinator,
        SystemRole.ManagementViewer
    };

    private static readonly string[] DefaultCategories =
    {
        "Security",
        "Staff",
        "Academic",
        "Template",
        "Assignment",
        "Assessment",
        "Observation",
        "CorrectiveAction",
        "Evidence",
        "Reporting",
        "Settings",
        "Notification",
        "SupportAccess"
    };

    public AuditService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
    }

    public void Stage(AuditEntryRequest entry)
    {
        var http = _httpContextAccessor.HttpContext;
        var resolvedTenantId = entry.TenantId ?? (_tenantContext.TenantId != Guid.Empty ? _tenantContext.TenantId : null);
        var resolvedSchoolId = entry.SchoolId ?? _tenantContext.SchoolId;
        var resolvedBranchId = entry.BranchId ?? _tenantContext.ActiveBranchId;
        var resolvedUserId = entry.UserId ?? (_tenantContext.UserId.HasValue && _tenantContext.UserId.Value != Guid.Empty ? _tenantContext.UserId : null);
        var resolvedEmail = entry.UserEmail ?? _tenantContext.UserEmail;
        var resolvedRole = entry.ActorRole ?? ResolvePrimaryRoleLabel();
        var correlationId = http?.TraceIdentifier;
        var ipAddress = http?.Connection?.RemoteIpAddress?.ToString();
        var userAgent = http?.Request?.Headers.UserAgent.FirstOrDefault();
        if (userAgent != null && userAgent.Length > 450)
        {
            userAgent = userAgent[..450];
        }

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = resolvedTenantId,
            SchoolId = resolvedSchoolId,
            BranchId = resolvedBranchId,
            UserId = resolvedUserId,
            UserEmail = resolvedEmail,
            ActorRole = resolvedRole,
            Action = entry.Action,
            Category = entry.Category,
            EntityType = entry.EntityType,
            EntityId = entry.EntityId,
            Outcome = string.IsNullOrWhiteSpace(entry.Outcome) ? "Succeeded" : entry.Outcome,
            Summary = string.IsNullOrWhiteSpace(entry.Summary) ? null : (entry.Summary.Length > 495 ? entry.Summary[..495] : entry.Summary),
            OldValuesJson = AuditRedactionPolicy.SerializeSafe(entry.OldValues),
            NewValuesJson = AuditRedactionPolicy.SerializeSafe(entry.NewValues),
            IpAddress = ipAddress,
            UserAgent = userAgent,
            CorrelationId = correlationId,
            SupportSessionId = entry.SupportSessionId ?? _tenantContext.SupportSessionId,
            TimestampUtc = DateTime.UtcNow
        });
    }

    public async Task RecordStandaloneAsync(AuditEntryRequest entry, CancellationToken ct = default)
    {
        Stage(entry);
        await _context.SaveChangesAsync(ct);
    }

    public async Task<AuditLogPageResponse> QueryLogsAsync(AuditFilterRequest filter, CancellationToken ct = default)
    {
        var scope = await ResolveAuditScopeAsync(ct);

        if (scope.PlatformOnly && (filter.SchoolId.HasValue || filter.BranchId.HasValue))
        {
            throw new UnauthorizedAccessException("An active tenant support session is required to filter audit history by school or campus.");
        }

        if (filter.SchoolId.HasValue && scope.AllowedSchoolId.HasValue && filter.SchoolId.Value != scope.AllowedSchoolId.Value)
        {
            throw new UnauthorizedAccessException("You are not authorized to view audit history for another school.");
        }

        if (filter.BranchId.HasValue && scope.RestrictedBranchIds != null && !scope.RestrictedBranchIds.Contains(filter.BranchId.Value))
        {
            throw new UnauthorizedAccessException("You are not authorized to view audit history for another campus.");
        }

        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 10, 100);

        var query = BuildScopedQuery(scope);

        if (filter.DateFrom.HasValue)
        {
            var fromUtc = DateTime.SpecifyKind(filter.DateFrom.Value.Date, DateTimeKind.Utc);
            query = query.Where(a => a.TimestampUtc >= fromUtc);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusiveUtc = DateTime.SpecifyKind(filter.DateTo.Value.Date.AddDays(1), DateTimeKind.Utc);
            query = query.Where(a => a.TimestampUtc < toExclusiveUtc);
        }

        if (filter.SchoolId.HasValue)
        {
            query = query.Where(a => a.SchoolId == filter.SchoolId.Value);
        }

        if (filter.BranchId.HasValue)
        {
            query = query.Where(a => a.BranchId == filter.BranchId.Value);
        }

        if (filter.UserId.HasValue)
        {
            query = query.Where(a => a.UserId == filter.UserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Category))
        {
            var cat = filter.Category.Trim();
            query = cat.ToLowerInvariant() switch
            {
                "settings" => query.Where(a => a.Category == cat || (a.Category == null && (a.Action.StartsWith("Settings.") || a.Action.StartsWith("School.") || a.Action.StartsWith("SchoolSettings.")))),
                "security" => query.Where(a => a.Category == cat || (a.Category == null && (a.Action.StartsWith("Security.") || a.Action.StartsWith("Auth.")))),
                "evidence" => query.Where(a => a.Category == cat || (a.Category == null && (a.Action.StartsWith("Evidence.") || a.Action.StartsWith("EvidenceFile.")))),
                "reporting" => query.Where(a => a.Category == cat || (a.Category == null && (a.Action.StartsWith("Reporting.") || a.Action.StartsWith("ReportExport.")))),
                _ => query.Where(a => a.Category == cat || (a.Category == null && a.Action.StartsWith(cat)))
            };
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityType))
        {
            var et = filter.EntityType.Trim();
            query = query.Where(a => a.EntityType == et);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityId))
        {
            var eid = filter.EntityId.Trim();
            query = query.Where(a => a.EntityId != null && a.EntityId.Contains(eid));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            query = query.Where(a =>
                (a.Summary != null && a.Summary.Contains(s)) ||
                a.Action.Contains(s) ||
                a.EntityType.Contains(s) ||
                (a.UserEmail != null && a.UserEmail.Contains(s)) ||
                (a.EntityId != null && a.EntityId.Contains(s)));
        }

        var totalCount = await query.CountAsync(ct);
        var totalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize);
        if (page > totalPages) page = totalPages;

        var rows = await query
            .OrderByDescending(a => a.TimestampUtc)
            .ThenByDescending(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var schoolIds = rows.Where(r => r.SchoolId.HasValue).Select(r => r.SchoolId!.Value).Distinct().ToList();
        var branchIds = rows.Where(r => r.BranchId.HasValue).Select(r => r.BranchId!.Value).Distinct().ToList();
        var userIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();

        var schoolNames = schoolIds.Count > 0
            ? await _context.Schools.IgnoreQueryFilters().AsNoTracking()
                .Where(s => schoolIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, ct)
            : new Dictionary<Guid, string>();

        var branchNames = branchIds.Count > 0
            ? await _context.Branches.IgnoreQueryFilters().AsNoTracking()
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.Name, ct)
            : new Dictionary<Guid, string>();

        var userNames = userIds.Count > 0
            ? await _context.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct)
            : new Dictionary<Guid, string>();

        var items = rows.Select(r =>
        {
            var redactedOld = scope.CanViewTechnicalDetails ? AuditRedactionPolicy.SanitizeJsonForStorageOrDisplay(r.OldValuesJson) : null;
            var redactedNew = scope.CanViewTechnicalDetails ? AuditRedactionPolicy.SanitizeJsonForStorageOrDisplay(r.NewValuesJson) : null;

            var diffs = AuditRedactionPolicy.ExtractFriendlyDiffs(r.OldValuesJson, r.NewValuesJson)
                .Select(d => new AuditFieldDiffDto(d.FieldLabel, d.PreviousValue, d.NewValue))
                .ToList();

            var actorName = r.UserId.HasValue && userNames.TryGetValue(r.UserId.Value, out var fullName)
                ? fullName
                : (r.UserEmail ?? "System");

            var category = !string.IsNullOrWhiteSpace(r.Category) ? r.Category : InferCategory(r.Action);
            var summary = !string.IsNullOrWhiteSpace(r.Summary) ? r.Summary : BuildFallbackSummary(actorName, r.Action, r.EntityType, diffs);

            return new AuditLogDto(
                Id: r.Id,
                TimestampUtc: r.TimestampUtc,
                TenantId: r.TenantId,
                SchoolId: r.SchoolId,
                SchoolName: r.SchoolId.HasValue && schoolNames.TryGetValue(r.SchoolId.Value, out var sn) ? sn : null,
                BranchId: r.BranchId,
                BranchName: r.BranchId.HasValue && branchNames.TryGetValue(r.BranchId.Value, out var bn) ? bn : null,
                UserId: r.UserId,
                UserEmail: r.UserEmail,
                ActorDisplayName: actorName,
                ActorRole: r.ActorRole,
                Action: r.Action,
                Category: category,
                EntityType: r.EntityType,
                EntityId: r.EntityId,
                Outcome: string.IsNullOrWhiteSpace(r.Outcome) ? "Succeeded" : r.Outcome,
                Summary: summary,
                Changes: diffs,
                CorrelationId: scope.CanViewTechnicalDetails ? r.CorrelationId : null,
                SupportSessionId: r.SupportSessionId,
                IpAddress: scope.CanViewTechnicalDetails ? r.IpAddress : null,
                RedactedOldValuesJson: redactedOld,
                RedactedNewValuesJson: redactedNew);
        }).ToList();

        return new AuditLogPageResponse(
            Items: items,
            TotalCount: totalCount,
            Page: page,
            PageSize: pageSize,
            TotalPages: totalPages,
            CanViewTechnicalDetails: scope.CanViewTechnicalDetails);
    }

    public async Task<AuditFilterOptionsDto> GetFilterOptionsAsync(CancellationToken ct = default)
    {
        var scope = await ResolveAuditScopeAsync(ct);

        if (scope.PlatformOnly)
        {
            var platformEntityTypes = await BuildScopedQuery(scope)
                .Select(a => a.EntityType)
                .Distinct()
                .OrderBy(e => e)
                .ToListAsync(ct);

            return new AuditFilterOptionsDto(
                Schools: Array.Empty<AuditFilterOptionDto>(),
                Branches: Array.Empty<AuditFilterOptionDto>(),
                Users: Array.Empty<AuditFilterOptionDto>(),
                Categories: DefaultCategories.Select(c => new AuditFilterOptionDto(c, c)).ToList(),
                EntityTypes: platformEntityTypes.Select(e => new AuditFilterOptionDto(e, e)).ToList());
        }

        var schoolsQuery = _context.Schools.IgnoreQueryFilters().AsNoTracking().Where(s => !s.IsDeleted);
        var branchesQuery = _context.Branches.IgnoreQueryFilters().AsNoTracking().Where(b => !b.IsDeleted);

        if (scope.TenantId.HasValue)
        {
            schoolsQuery = schoolsQuery.Where(s => s.TenantId == scope.TenantId.Value);
            branchesQuery = branchesQuery.Where(b => b.TenantId == scope.TenantId.Value);
        }

        if (scope.AllowedSchoolId.HasValue)
        {
            schoolsQuery = schoolsQuery.Where(s => s.Id == scope.AllowedSchoolId.Value);
            branchesQuery = branchesQuery.Where(b => b.SchoolId == scope.AllowedSchoolId.Value);
        }

        if (scope.RestrictedBranchIds != null)
        {
            branchesQuery = branchesQuery.Where(b => scope.RestrictedBranchIds.Contains(b.Id));
        }

        var schools = await schoolsQuery
            .OrderBy(s => s.Name)
            .Select(s => new AuditFilterOptionDto(s.Id.ToString(), s.Name))
            .ToListAsync(ct);

        var branches = await branchesQuery
            .OrderBy(b => b.Name)
            .Select(b => new AuditFilterOptionDto(b.Id.ToString(), b.Name))
            .ToListAsync(ct);

        var usersQuery = _context.DomainUsers.IgnoreQueryFilters().AsNoTracking().Where(u => !u.IsDeleted);
        if (scope.TenantId.HasValue)
        {
            var tid = scope.TenantId.Value;
            usersQuery = usersQuery.Where(u => u.TenantMemberships.Any(m => m.TenantId == tid && !m.IsDeleted));
        }

        var users = await usersQuery
            .OrderBy(u => u.FullName)
            .Select(u => new AuditFilterOptionDto(u.Id.ToString(), $"{u.FullName} ({u.Email})"))
            .ToListAsync(ct);

        var entityTypes = await BuildScopedQuery(scope)
            .Select(a => a.EntityType)
            .Distinct()
            .OrderBy(e => e)
            .ToListAsync(ct);

        return new AuditFilterOptionsDto(
            Schools: schools,
            Branches: branches,
            Users: users,
            Categories: DefaultCategories.Select(c => new AuditFilterOptionDto(c, c)).ToList(),
            EntityTypes: entityTypes.Select(e => new AuditFilterOptionDto(e, e)).ToList());
    }

    private IQueryable<AuditLog> BuildScopedQuery(AuditQueryScope scope)
    {
        var query = _context.AuditLogs.AsNoTracking();

        if (scope.PlatformOnly)
        {
            return query.Where(a => a.TenantId == null);
        }

        if (scope.TenantId.HasValue)
        {
            query = query.Where(a => a.TenantId == scope.TenantId.Value);
        }

        if (scope.AllowedSchoolId.HasValue)
        {
            query = query.Where(a => a.SchoolId == scope.AllowedSchoolId.Value);
        }

        if (scope.RestrictedBranchIds != null)
        {
            query = query.Where(a => a.BranchId.HasValue && scope.RestrictedBranchIds.Contains(a.BranchId.Value));
        }

        return query;
    }

    private async Task<AuditQueryScope> ResolveAuditScopeAsync(CancellationToken ct)
    {
        if (!_tenantContext.IsAuthenticated || !_tenantContext.UserId.HasValue)
            throw new UnauthorizedAccessException("Authentication is required to view audit history.");

        bool hasAuthorizedRole = AuditViewerRoles.Any(r => _tenantContext.HasRole(r));
        if (!hasAuthorizedRole)
            throw new UnauthorizedAccessException("You do not have permission to view audit history.");

        if (_tenantContext.IsPlatformAdmin)
        {
            var uid = _tenantContext.UserId.Value;
            var isVerifiedAdmin = await _context.Users.AsNoTracking()
                .AnyAsync(u => u.Id == uid && u.IsPlatformAdmin && u.IsActive, ct);
            if (!isVerifiedAdmin)
                throw new UnauthorizedAccessException("PlatformAdmin privileges have been revoked or deactivated.");

            if (_tenantContext.SupportSessionId.HasValue)
            {
                var now = DateTime.UtcNow;
                var session = await _context.SupportSessions.AsNoTracking()
                    .FirstOrDefaultAsync(s =>
                        s.Id == _tenantContext.SupportSessionId.Value &&
                        s.PlatformAdminUserId == uid &&
                        s.Status == SupportSessionStatus.Active &&
                        s.ExpiresAtUtc > now, ct);

                if (session == null)
                    throw new UnauthorizedAccessException("Support access session is invalid, expired, or has ended.");

                return new AuditQueryScope
                {
                    IsPlatformAdmin = true,
                    IsOwner = false,
                    PlatformOnly = false,
                    TenantId = session.TargetTenantId,
                    AllowedSchoolId = session.TargetSchoolId,
                    RestrictedBranchIds = session.TargetBranchId.HasValue
                        ? new HashSet<Guid> { session.TargetBranchId.Value }
                        : null,
                    CanViewTechnicalDetails = true
                };
            }

            return new AuditQueryScope
            {
                IsPlatformAdmin = true,
                IsOwner = false,
                PlatformOnly = true,
                TenantId = null,
                AllowedSchoolId = null,
                RestrictedBranchIds = null,
                CanViewTechnicalDetails = true
            };
        }

        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty)
            throw new UnauthorizedAccessException("Active organization context is required.");

        if (_tenantContext.HasRole(SystemRole.Owner))
        {
            return new AuditQueryScope
            {
                IsPlatformAdmin = false,
                IsOwner = true,
                TenantId = tenantId,
                AllowedSchoolId = null,
                RestrictedBranchIds = null,
                CanViewTechnicalDetails = true
            };
        }

        if (_tenantContext.HasRole(SystemRole.Principal) ||
            _tenantContext.HasRole(SystemRole.AcademicHead) ||
            _tenantContext.HasRole(SystemRole.SchoolAdmin))
        {
            return new AuditQueryScope
            {
                IsPlatformAdmin = false,
                IsOwner = false,
                TenantId = tenantId,
                AllowedSchoolId = _tenantContext.SchoolId,
                RestrictedBranchIds = null,
                CanViewTechnicalDetails = true
            };
        }

        // SeniorCoordinator or ManagementViewer: read-only, no raw JSON technical details
        HashSet<Guid>? branchRestrictions = null;
        if (_tenantContext.HasRole(SystemRole.SeniorCoordinator))
        {
            var grants = await _context.UserScopeGrants.IgnoreQueryFilters().AsNoTracking()
                .Where(g => g.UserId == _tenantContext.UserId.Value && g.TenantId == tenantId && g.IsActive && !g.IsDeleted)
                .Select(g => g.BranchId)
                .Distinct()
                .ToListAsync(ct);

            if (grants.Count > 0)
            {
                branchRestrictions = grants.ToHashSet();
            }
            else if (_tenantContext.ActiveBranchId.HasValue)
            {
                branchRestrictions = new HashSet<Guid> { _tenantContext.ActiveBranchId.Value };
            }
        }

        return new AuditQueryScope
        {
            IsPlatformAdmin = false,
            IsOwner = false,
            TenantId = tenantId,
            AllowedSchoolId = _tenantContext.SchoolId,
            RestrictedBranchIds = branchRestrictions,
            CanViewTechnicalDetails = false
        };
    }

    private string ResolvePrimaryRoleLabel()
    {
        if (_tenantContext.IsPlatformAdmin) return nameof(SystemRole.PlatformAdmin);
        foreach (var role in Enum.GetValues<SystemRole>())
        {
            if (role != SystemRole.PlatformAdmin && _tenantContext.HasRole(role))
                return role.ToString();
        }
        return _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.Role)?.Value ?? "User";
    }

    private static string InferCategory(string action)
    {
        var dot = action.IndexOf('.');
        if (dot <= 0) return "General";
        var prefix = action[..dot];
        return prefix switch
        {
            "Auth" => "Security",
            "Staff" => "Staff",
            "School" or "SchoolSettings" => "Settings",
            "EvidenceFile" => "Evidence",
            "ReportExport" => "Reporting",
            "SupportAccess" => "SupportAccess",
            _ => prefix
        };
    }

    private static string BuildFallbackSummary(string actorName, string action, string entityType, IReadOnlyList<AuditFieldDiffDto> diffs)
    {
        var readableAction = action.Replace(".", " — ");
        if (diffs.Count == 1 && diffs[0].PreviousValue != null && diffs[0].NewValue != null)
        {
            return $"{actorName} updated {diffs[0].FieldLabel} from {diffs[0].PreviousValue} to {diffs[0].NewValue}.";
        }
        return $"{actorName} performed {readableAction} on {entityType}.";
    }

    private sealed class AuditQueryScope
    {
        public bool IsPlatformAdmin { get; init; }
        public bool IsOwner { get; init; }
        public bool PlatformOnly { get; init; }
        public Guid? TenantId { get; init; }
        public Guid? AllowedSchoolId { get; init; }
        public HashSet<Guid>? RestrictedBranchIds { get; init; }
        public bool CanViewTechnicalDetails { get; init; }
    }
}
