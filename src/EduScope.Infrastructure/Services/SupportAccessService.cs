using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Audit;
using EduScope.Domain.Entities.Audit;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class SupportAccessService : ISupportAccessService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IAuditService _auditService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public SupportAccessService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IAuditService auditService,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _tenantContext = tenantContext;
        _auditService = auditService;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<SupportSessionDto> StartSessionAsync(StartSupportSessionRequest request, CancellationToken ct = default)
    {
        var adminUserId = await VerifyActivePlatformAdminAsync(ct);

        if (request.TargetTenantId == Guid.Empty)
            throw new InvalidOperationException("A target organization must be selected.");

        var trimmedReason = request.Reason?.Trim() ?? string.Empty;
        if (trimmedReason.Length < 10 || trimmedReason.Length > 500)
            throw new InvalidOperationException("A support reason between 10 and 500 characters is required.");

        var durationMinutes = Math.Clamp(request.DurationMinutes, 15, 240);

        var tenant = await _context.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == request.TargetTenantId && !t.IsDeleted, ct)
            ?? throw new KeyNotFoundException("Target organization was not found.");

        string? schoolName = null;
        if (request.TargetSchoolId.HasValue)
        {
            var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == request.TargetSchoolId.Value && s.TenantId == tenant.Id && !s.IsDeleted, ct)
                ?? throw new InvalidOperationException("Target school does not belong to the selected organization.");
            schoolName = school.Name;
        }

        string? branchName = null;
        if (request.TargetBranchId.HasValue)
        {
            var branch = await _context.Branches.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(b =>
                    b.Id == request.TargetBranchId.Value &&
                    b.TenantId == tenant.Id &&
                    (!request.TargetSchoolId.HasValue || b.SchoolId == request.TargetSchoolId.Value) &&
                    !b.IsDeleted, ct)
                ?? throw new InvalidOperationException("Target branch does not belong to the selected organization/school.");
            branchName = branch.Name;
        }

        var now = DateTime.UtcNow;

        // Automatically close any prior active support sessions for this admin to prevent silent context overlap
        var priorActive = await _context.SupportSessions
            .Where(s => s.PlatformAdminUserId == adminUserId && s.Status == SupportSessionStatus.Active)
            .ToListAsync(ct);

        foreach (var prev in priorActive)
        {
            prev.Status = prev.ExpiresAtUtc <= now ? SupportSessionStatus.Expired : SupportSessionStatus.Ended;
            prev.EndedAtUtc = now;
            prev.EndedByEmail = _tenantContext.UserEmail;
        }

        var http = _httpContextAccessor.HttpContext;
        var session = new SupportSession
        {
            PlatformAdminUserId = adminUserId,
            PlatformAdminEmail = _tenantContext.UserEmail ?? "admin@eduscope.app",
            TargetTenantId = tenant.Id,
            TargetSchoolId = request.TargetSchoolId,
            TargetBranchId = request.TargetBranchId,
            Reason = trimmedReason,
            AccessMode = SupportAccessMode.ReadOnly,
            Status = SupportSessionStatus.Active,
            StartedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(durationMinutes),
            IpAddress = http?.Connection?.RemoteIpAddress?.ToString(),
            UserAgent = http?.Request?.Headers.UserAgent.FirstOrDefault()
        };

        _context.SupportSessions.Add(session);

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = tenant.Id,
            SchoolId = request.TargetSchoolId,
            BranchId = request.TargetBranchId,
            UserId = adminUserId,
            UserEmail = session.PlatformAdminEmail,
            ActorRole = "PlatformAdmin",
            Action = "SupportAccess.Activated",
            Category = "SupportAccess",
            EntityType = nameof(SupportSession),
            EntityId = session.Id.ToString(),
            Outcome = "Succeeded",
            Summary = $"Platform Admin activated read-only support access for {tenant.Name}" +
                      (schoolName != null ? $" ({schoolName})" : string.Empty) +
                      $" for {durationMinutes} minutes.",
            NewValues = new
            {
                TargetTenant = tenant.Name,
                TargetSchool = schoolName,
                TargetBranch = branchName,
                Reason = trimmedReason,
                AccessMode = session.AccessMode.ToString(),
                ExpiresAtUtc = session.ExpiresAtUtc
            },
            SupportSessionId = session.Id
        });

        await _context.SaveChangesAsync(ct);

        return MapDto(session, tenant.Name, schoolName, branchName, now);
    }

    public async Task<SupportSessionDto?> EndSessionAsync(Guid sessionId, EndSupportSessionRequest? request = null, CancellationToken ct = default)
    {
        var adminUserId = await VerifyActivePlatformAdminAsync(ct);

        var session = await _context.SupportSessions
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.PlatformAdminUserId == adminUserId, ct);

        if (session == null)
            return null;

        var now = DateTime.UtcNow;
        if (session.Status == SupportSessionStatus.Active)
        {
            session.Status = session.ExpiresAtUtc <= now ? SupportSessionStatus.Expired : SupportSessionStatus.Ended;
            session.EndedAtUtc = now;
            session.EndedByEmail = _tenantContext.UserEmail;

            _auditService.Stage(new AuditEntryRequest
            {
                TenantId = session.TargetTenantId,
                SchoolId = session.TargetSchoolId,
                BranchId = session.TargetBranchId,
                UserId = adminUserId,
                UserEmail = _tenantContext.UserEmail,
                ActorRole = "PlatformAdmin",
                Action = "SupportAccess.Ended",
                Category = "SupportAccess",
                EntityType = nameof(SupportSession),
                EntityId = session.Id.ToString(),
                Outcome = "Succeeded",
                Summary = "Platform Admin ended support access session.",
                NewValues = new
                {
                    Status = session.Status.ToString(),
                    EndedAtUtc = now,
                    Note = string.IsNullOrWhiteSpace(request?.Note) ? null : request.Note.Trim()
                },
                SupportSessionId = session.Id
            });

            await _context.SaveChangesAsync(ct);
        }

        return await HydrateSingleAsync(session, ct);
    }

    public async Task<SupportSessionDto?> GetActiveSessionAsync(Guid? sessionId = null, CancellationToken ct = default)
    {
        var adminUserId = await VerifyActivePlatformAdminAsync(ct);
        var now = DateTime.UtcNow;

        var query = _context.SupportSessions.AsNoTracking()
            .Where(s => s.PlatformAdminUserId == adminUserId && s.Status == SupportSessionStatus.Active && s.ExpiresAtUtc > now);

        if (sessionId.HasValue)
        {
            query = query.Where(s => s.Id == sessionId.Value);
        }

        var session = await query
            .OrderByDescending(s => s.StartedAtUtc)
            .FirstOrDefaultAsync(ct);

        return session == null ? null : await HydrateSingleAsync(session, ct);
    }

    public async Task<IReadOnlyList<SupportSessionDto>> GetRecentSessionsAsync(int take = 20, CancellationToken ct = default)
    {
        var adminUserId = await VerifyActivePlatformAdminAsync(ct);
        var sessions = await _context.SupportSessions.AsNoTracking()
            .Where(s => s.PlatformAdminUserId == adminUserId)
            .OrderByDescending(s => s.StartedAtUtc)
            .Take(Math.Clamp(take, 1, 50))
            .ToListAsync(ct);

        var result = new List<SupportSessionDto>(sessions.Count);
        foreach (var s in sessions)
        {
            result.Add(await HydrateSingleAsync(s, ct));
        }
        return result;
    }

    private async Task<Guid> VerifyActivePlatformAdminAsync(CancellationToken ct)
    {
        if (!_tenantContext.IsAuthenticated || !_tenantContext.IsPlatformAdmin || !_tenantContext.UserId.HasValue)
            throw new UnauthorizedAccessException("Only an active Platform Administrator can manage support sessions.");

        var uid = _tenantContext.UserId.Value;
        var isVerified = await _context.Users.AsNoTracking()
            .AnyAsync(u => u.Id == uid && u.IsPlatformAdmin && u.IsActive, ct);

        if (!isVerified)
            throw new UnauthorizedAccessException("Platform Administrator privileges have been revoked or deactivated.");

        return uid;
    }

    private async Task<SupportSessionDto> HydrateSingleAsync(SupportSession s, CancellationToken ct)
    {
        var tenantName = await _context.Tenants.AsNoTracking()
            .Where(t => t.Id == s.TargetTenantId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync(ct);

        string? schoolName = s.TargetSchoolId.HasValue
            ? await _context.Schools.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == s.TargetSchoolId.Value)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(ct)
            : null;

        string? branchName = s.TargetBranchId.HasValue
            ? await _context.Branches.IgnoreQueryFilters().AsNoTracking()
                .Where(x => x.Id == s.TargetBranchId.Value)
                .Select(x => x.Name)
                .FirstOrDefaultAsync(ct)
            : null;

        return MapDto(s, tenantName, schoolName, branchName, DateTime.UtcNow);
    }

    private static SupportSessionDto MapDto(
        SupportSession s,
        string? tenantName,
        string? schoolName,
        string? branchName,
        DateTime nowUtc)
    {
        var isActiveNow = s.Status == SupportSessionStatus.Active && s.ExpiresAtUtc > nowUtc;
        var effectiveStatus = s.Status == SupportSessionStatus.Active && s.ExpiresAtUtc <= nowUtc
            ? SupportSessionStatus.Expired.ToString()
            : s.Status.ToString();

        return new SupportSessionDto(
            Id: s.Id,
            PlatformAdminUserId: s.PlatformAdminUserId,
            PlatformAdminEmail: s.PlatformAdminEmail,
            TargetTenantId: s.TargetTenantId,
            TargetTenantName: tenantName,
            TargetSchoolId: s.TargetSchoolId,
            TargetSchoolName: schoolName,
            TargetBranchId: s.TargetBranchId,
            TargetBranchName: branchName,
            Reason: s.Reason,
            AccessMode: s.AccessMode.ToString(),
            Status: effectiveStatus,
            StartedAtUtc: s.StartedAtUtc,
            ExpiresAtUtc: s.ExpiresAtUtc,
            EndedAtUtc: s.EndedAtUtc,
            IsActiveNow: isActiveNow);
    }
}
