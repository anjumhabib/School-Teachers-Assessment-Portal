using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Staff;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class CoordinatorScopeService : ICoordinatorScopeService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;

    public CoordinatorScopeService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext)
    {
        _context = context;
        _tenantContext = tenantContext;
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId != Guid.Empty)
            return _tenantContext.TenantId;

        throw new UnauthorizedAccessException("Active tenant context is required.");
    }

    public async Task<CoordinatorScopeSummaryDto> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var query = _context.UserScopeGrants.IgnoreQueryFilters()
            .Include(g => g.School)
            .Include(g => g.Branch)
            .Where(g => g.UserId == userId && g.TenantId == tenantId && g.IsActive && !g.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(g => g.BranchId == branchId.Value);
        }

        var grants = await query.ToListAsync(cancellationToken);

        var user = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u =>
                u.Id == userId &&
                !u.IsDeleted &&
                u.TenantMemberships.Any(m => m.TenantId == tenantId && !m.IsDeleted),
                cancellationToken);

        if (user == null)
        {
            throw new KeyNotFoundException($"Staff member '{userId}' was not found in the active organization.");
        }

        var isSuperCoordinator = grants.Any(g =>
            string.IsNullOrEmpty(g.ScopedGrade) &&
            string.IsNullOrEmpty(g.ScopedSection) &&
            string.IsNullOrEmpty(g.ScopedSubject));

        var authorizedBranches = grants.Select(g => g.BranchId).Distinct().ToList();
        var authorizedGrades = grants.Where(g => !string.IsNullOrEmpty(g.ScopedGrade)).Select(g => g.ScopedGrade!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var authorizedSections = grants.Where(g => !string.IsNullOrEmpty(g.ScopedSection)).Select(g => g.ScopedSection!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var authorizedSubjects = grants.Where(g => !string.IsNullOrEmpty(g.ScopedSubject)).Select(g => g.ScopedSubject!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var grantDtos = grants.Select(g => new UserScopeGrantDto
        {
            Id = g.Id,
            UserId = g.UserId,
            TenantId = g.TenantId,
            SchoolId = g.SchoolId,
            SchoolName = g.School?.Name ?? string.Empty,
            BranchId = g.BranchId,
            BranchName = g.Branch?.Name ?? string.Empty,
            Role = g.Role.ToString(),
            ScopedGrade = g.ScopedGrade,
            ScopedSection = g.ScopedSection,
            ScopedSubject = g.ScopedSubject,
            EffectiveFromUtc = g.EffectiveFromUtc,
            EffectiveToUtc = g.EffectiveToUtc,
            IsActive = g.IsActive,
            CreatedAtUtc = g.CreatedAtUtc
        }).ToList();

        return new CoordinatorScopeSummaryDto
        {
            UserId = userId,
            CoordinatorName = user?.FullName ?? "Unknown",
            IsSuperCoordinator = isSuperCoordinator,
            AuthorizedBranchIds = authorizedBranches,
            AuthorizedGrades = authorizedGrades,
            AuthorizedSections = authorizedSections,
            AuthorizedSubjects = authorizedSubjects,
            ActiveGrants = grantDtos
        };
    }

    public async Task<bool> CanEvaluateOccurrenceAsync(Guid coordinatorUserId, Guid branchId, string? gradeName, string? sectionName, string? subjectName, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        var now = DateTime.UtcNow;

        var grants = await _context.UserScopeGrants.IgnoreQueryFilters()
            .Where(g => g.UserId == coordinatorUserId &&
                        g.TenantId == tenantId &&
                        g.BranchId == branchId &&
                        g.IsActive &&
                        !g.IsDeleted &&
                        (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= now) &&
                        (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= now))
            .ToListAsync(cancellationToken);

        if (!grants.Any())
        {
            return false; // Cross-branch denial
        }

        foreach (var grant in grants)
        {
            // Grade check: null or empty means all grades in branch
            bool gradeMatch = string.IsNullOrEmpty(grant.ScopedGrade) ||
                              string.IsNullOrEmpty(gradeName) ||
                              string.Equals(grant.ScopedGrade.Trim(), gradeName.Trim(), StringComparison.OrdinalIgnoreCase);

            // Section check: null or empty means all sections in branch/grade
            bool sectionMatch = string.IsNullOrEmpty(grant.ScopedSection) ||
                                string.IsNullOrEmpty(sectionName) ||
                                string.Equals(grant.ScopedSection.Trim(), sectionName.Trim(), StringComparison.OrdinalIgnoreCase);

            // Subject check: null or empty means all subjects
            bool subjectMatch = string.IsNullOrEmpty(grant.ScopedSubject) ||
                                string.IsNullOrEmpty(subjectName) ||
                                string.Equals(grant.ScopedSubject.Trim(), subjectName.Trim(), StringComparison.OrdinalIgnoreCase);

            if (gradeMatch && sectionMatch && subjectMatch)
            {
                return true; // Authorized under this grant rule
            }
        }

        return false;
    }

    public async Task<IReadOnlyList<string>> GetAuthorizedGradeNamesAsync(Guid coordinatorUserId, Guid branchId, CancellationToken cancellationToken = default)
    {
        var summary = await GetCoordinatorScopeSummaryAsync(coordinatorUserId, branchId, cancellationToken);
        return summary.AuthorizedGrades;
    }

    public async Task<IReadOnlyList<string>> GetAuthorizedSubjectNamesAsync(Guid coordinatorUserId, Guid branchId, CancellationToken cancellationToken = default)
    {
        var summary = await GetCoordinatorScopeSummaryAsync(coordinatorUserId, branchId, cancellationToken);
        return summary.AuthorizedSubjects;
    }
}
