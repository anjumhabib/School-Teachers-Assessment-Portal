using System.Security.Claims;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Contracts.Reports;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

internal sealed class ReportingGrantConstraint
{
    public Guid BranchId { get; init; }
    public bool IsUnrestrictedInBranch { get; init; }
    public string? ScopedSubjectLower { get; init; }
    public List<Guid> MatchingSubjectIds { get; init; } = new();
    public string? ScopedGradeLower { get; init; }
    public List<Guid> MatchingGradeIds { get; init; } = new();
    public string? ScopedSectionLower { get; init; }
    public List<Guid> MatchingSectionIds { get; init; } = new();
}

internal sealed class ReportingScopeContext
{
    public Guid TenantId { get; init; }
    public Guid CurrentUserId { get; init; }
    public bool IsPlatformAdmin { get; init; }
    public bool RequiresSupportContext { get; init; }
    public bool IsOwnerOrOrgWide { get; init; }
    public bool IsPrincipalScope { get; init; }
    public bool IsBranchSupervisorScope { get; init; }
    public bool IsSchoolAdminOversight { get; init; }
    public bool IsCoordinatorOnly { get; init; }
    public bool IsTeacherOnly { get; init; }
    public bool HasTeacherRole { get; init; }
    public bool HasSupervisoryOrOversightAccess =>
        IsOwnerOrOrgWide || IsPrincipalScope || IsBranchSupervisorScope || IsSchoolAdminOversight;

    public string RoleDisplay { get; init; } = string.Empty;
    public HashSet<Guid> AllowedSchoolIds { get; init; } = new();
    public HashSet<Guid> AllowedBranchIds { get; init; } = new();
    public List<School> AuthorizedSchools { get; init; } = new();
    public List<Branch> AuthorizedBranches { get; init; } = new();
    public List<ReportingGrantConstraint> GrantConstraints { get; init; } = new();
    public bool HasGranularAcademicConstraints =>
        GrantConstraints.Count > 0 && !GrantConstraints.All(g => g.IsUnrestrictedInBranch);

    public bool CanViewAssessmentSummary => HasSupervisoryOrOversightAccess;
    public bool CanViewCoordinatorWorkload => HasSupervisoryOrOversightAccess || IsCoordinatorOnly;
    public bool CanViewTeacherObservations => HasSupervisoryOrOversightAccess || HasTeacherRole;
    public bool CanViewStudentAssessments => HasSupervisoryOrOversightAccess;
    public bool CanViewCorrectiveActions => HasSupervisoryOrOversightAccess || IsCoordinatorOnly || HasTeacherRole;
    public bool CanViewSchoolComparison =>
        IsOwnerOrOrgWide ||
        IsPrincipalScope ||
        (IsPlatformAdmin && !RequiresSupportContext && AllowedSchoolIds.Count > 0);

    public bool CanExportDocx { get; init; }
    public bool CanExportPdf { get; init; }
    public bool CanExportCsv { get; init; }

    public bool CanExportFormat(ReportExportFormat format) => format switch
    {
        ReportExportFormat.Docx => CanExportDocx,
        ReportExportFormat.Pdf => CanExportPdf,
        ReportExportFormat.Csv => CanExportCsv,
        _ => false
    };
}

internal sealed class ReportingScopeResolver
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public ReportingScopeResolver(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _tenantContext = tenantContext;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<ReportingScopeContext> ResolveAsync(CancellationToken ct)
    {
        var raw = await ResolveCoreAsync(ct);
        if (raw.RequiresSupportContext)
            return raw;

        var (canDocx, canPdf, canCsv) = ResolveExportPermissions(raw);
        return new ReportingScopeContext
        {
            TenantId = raw.TenantId,
            CurrentUserId = raw.CurrentUserId,
            IsPlatformAdmin = raw.IsPlatformAdmin,
            RequiresSupportContext = raw.RequiresSupportContext,
            IsOwnerOrOrgWide = raw.IsOwnerOrOrgWide,
            IsPrincipalScope = raw.IsPrincipalScope,
            IsBranchSupervisorScope = raw.IsBranchSupervisorScope,
            IsSchoolAdminOversight = raw.IsSchoolAdminOversight,
            IsCoordinatorOnly = raw.IsCoordinatorOnly,
            IsTeacherOnly = raw.IsTeacherOnly,
            HasTeacherRole = raw.HasTeacherRole,
            RoleDisplay = raw.RoleDisplay,
            AllowedSchoolIds = raw.AllowedSchoolIds,
            AllowedBranchIds = raw.AllowedBranchIds,
            AuthorizedSchools = raw.AuthorizedSchools,
            AuthorizedBranches = raw.AuthorizedBranches,
            GrantConstraints = raw.GrantConstraints,
            CanExportDocx = canDocx,
            CanExportPdf = canPdf,
            CanExportCsv = canCsv
        };
    }

    private (bool CanDocx, bool CanPdf, bool CanCsv) ResolveExportPermissions(ReportingScopeContext scope)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var exportClaims = user?.Claims
            .Where(c => string.Equals(c.Type, "permission", StringComparison.OrdinalIgnoreCase) &&
                        c.Value.StartsWith("Reports.Export", StringComparison.OrdinalIgnoreCase))
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (exportClaims != null && exportClaims.Count > 0)
        {
            return (
                exportClaims.Contains("Reports.ExportDOCX"),
                exportClaims.Contains("Reports.ExportPDF"),
                exportClaims.Contains("Reports.ExportCSV"));
        }

        // SchoolAdmin has read-only reporting access by default (ROLE_PERMISSION_MATRIX.md: Reports.Export = Read)
        if (scope.IsSchoolAdminOversight)
            return (false, false, false);

        bool allowedByRole = scope.IsOwnerOrOrgWide ||
                             scope.IsPrincipalScope ||
                             scope.IsBranchSupervisorScope ||
                             scope.IsCoordinatorOnly ||
                             scope.HasTeacherRole ||
                             (scope.IsPlatformAdmin && !scope.RequiresSupportContext && scope.AllowedSchoolIds.Count > 0);

        return allowedByRole ? (true, true, true) : (false, false, false);
    }

    private async Task<ReportingScopeContext> ResolveCoreAsync(CancellationToken ct)
    {
        if (!_tenantContext.IsAuthenticated)
            throw new UnauthorizedAccessException("Authentication is required to access reports.");

        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var isPlatformAdmin = _tenantContext.IsPlatformAdmin;
        var isOwner = _tenantContext.HasRole(SystemRole.Owner);
        var isPrincipal = _tenantContext.HasRole(SystemRole.Principal) ||
                          _tenantContext.HasRole(SystemRole.AcademicHead) ||
                          IsRolePresent("VicePrincipal");
        var isSeniorOrBranchMgr = _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                                  _tenantContext.HasRole(SystemRole.BranchManager);
        var isHod = _tenantContext.HasRole(SystemRole.HOD) || IsRolePresent("HeadOfDepartment");
        var isSchoolAdmin = _tenantContext.HasRole(SystemRole.SchoolAdmin);
        var isManagementViewer = _tenantContext.HasRole(SystemRole.ManagementViewer);
        var isCoordinator = _tenantContext.HasRole(SystemRole.Coordinator);
        var isTeacher = _tenantContext.HasRole(SystemRole.Teacher);

        if (isPlatformAdmin)
        {
            return await ResolvePlatformAdminScopeAsync(currentUserId, isTeacher, ct);
        }

        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty)
            throw new UnauthorizedAccessException("An active organization tenant context is required for reporting.");

        var schools = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && !s.IsDeleted)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.TenantId == tenantId && !b.IsDeleted)
            .OrderBy(b => b.Name)
            .ToListAsync(ct);

        // Load active scope grants if any
        var now = DateTime.UtcNow;
        var activeGrants = currentUserId != Guid.Empty
            ? await _context.UserScopeGrants.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(g => g.TenantId == tenantId &&
                            g.UserId == currentUserId &&
                            g.IsActive &&
                            !g.IsDeleted &&
                            (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= now) &&
                            (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= now))
                .ToListAsync(ct)
            : new List<UserScopeGrant>();

        // 1. Organization Owner
        if (isOwner)
        {
            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsOwnerOrOrgWide = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "Owner",
                AllowedSchoolIds = schools.Select(s => s.Id).ToHashSet(),
                AllowedBranchIds = branches.Select(b => b.Id).ToHashSet(),
                AuthorizedSchools = schools,
                AuthorizedBranches = branches
            };
        }

        // 2. Principal / AcademicHead / VicePrincipal (school-wide)
        if (isPrincipal)
        {
            var schoolIds = new HashSet<Guid>();
            if (_tenantContext.SchoolId.HasValue)
            {
                if (schools.Any(s => s.Id == _tenantContext.SchoolId.Value))
                    schoolIds.Add(_tenantContext.SchoolId.Value);
            }
            else if (activeGrants.Count > 0)
            {
                foreach (var g in activeGrants)
                {
                    if (schools.Any(s => s.Id == g.SchoolId))
                        schoolIds.Add(g.SchoolId);
                }
            }

            if (schoolIds.Count == 0)
                throw new UnauthorizedAccessException("No authorized school context is assigned to this Principal account.");

            var authSchools = schools.Where(s => schoolIds.Contains(s.Id)).ToList();
            var authBranches = branches.Where(b => schoolIds.Contains(b.SchoolId)).ToList();

            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsPrincipalScope = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "Principal",
                AllowedSchoolIds = schoolIds,
                AllowedBranchIds = authBranches.Select(b => b.Id).ToHashSet(),
                AuthorizedSchools = authSchools,
                AuthorizedBranches = authBranches
            };
        }

        // 3. ManagementViewer (requires explicit SchoolId, UserScopeGrants, or explicit Reports.ViewConsolidated permission claim)
        if (isManagementViewer && !isSeniorOrBranchMgr && !isHod && !isSchoolAdmin)
        {
            bool hasConsolidatedPerm = _httpContextAccessor.HttpContext?.User?.HasClaim(
                c => string.Equals(c.Type, "permission", StringComparison.OrdinalIgnoreCase) &&
                     string.Equals(c.Value, "Reports.ViewConsolidated", StringComparison.OrdinalIgnoreCase)) == true;

            if (activeGrants.Count > 0)
            {
                var grantBranchIds = activeGrants.Select(g => g.BranchId).ToHashSet();
                var grantSchoolIds = branches.Where(b => grantBranchIds.Contains(b.Id)).Select(b => b.SchoolId).ToHashSet();
                var authSchools = schools.Where(s => grantSchoolIds.Contains(s.Id)).ToList();
                var authBranches = branches.Where(b => grantBranchIds.Contains(b.Id)).ToList();
                var constraints = await BuildGrantConstraintsAsync(tenantId, activeGrants, ct);

                return new ReportingScopeContext
                {
                    TenantId = tenantId,
                    CurrentUserId = currentUserId,
                    IsPrincipalScope = authSchools.Count == 1,
                    IsOwnerOrOrgWide = authSchools.Count > 1,
                    HasTeacherRole = isTeacher,
                    RoleDisplay = "Management Viewer",
                    AllowedSchoolIds = grantSchoolIds,
                    AllowedBranchIds = grantBranchIds,
                    AuthorizedSchools = authSchools,
                    AuthorizedBranches = authBranches,
                    GrantConstraints = constraints
                };
            }

            if (_tenantContext.SchoolId.HasValue && schools.Any(s => s.Id == _tenantContext.SchoolId.Value))
            {
                var sid = _tenantContext.SchoolId.Value;
                var authSchools = schools.Where(s => s.Id == sid).ToList();
                var authBranches = branches.Where(b => b.SchoolId == sid).ToList();
                return new ReportingScopeContext
                {
                    TenantId = tenantId,
                    CurrentUserId = currentUserId,
                    IsPrincipalScope = true,
                    HasTeacherRole = isTeacher,
                    RoleDisplay = "Management Viewer",
                    AllowedSchoolIds = new HashSet<Guid> { sid },
                    AllowedBranchIds = authBranches.Select(b => b.Id).ToHashSet(),
                    AuthorizedSchools = authSchools,
                    AuthorizedBranches = authBranches
                };
            }

            if (hasConsolidatedPerm)
            {
                return new ReportingScopeContext
                {
                    TenantId = tenantId,
                    CurrentUserId = currentUserId,
                    IsOwnerOrOrgWide = true,
                    HasTeacherRole = isTeacher,
                    RoleDisplay = "Management Viewer",
                    AllowedSchoolIds = schools.Select(s => s.Id).ToHashSet(),
                    AllowedBranchIds = branches.Select(b => b.Id).ToHashSet(),
                    AuthorizedSchools = schools,
                    AuthorizedBranches = branches
                };
            }

            throw new UnauthorizedAccessException("Management Viewer access requires an explicit school scope or consolidated reporting permission.");
        }

        // 4. SeniorCoordinator / BranchManager / HOD (branch + optional grade/section/subject grants)
        if (isSeniorOrBranchMgr || isHod)
        {
            var branchIds = activeGrants.Select(g => g.BranchId).ToHashSet();
            if (branchIds.Count == 0 && _tenantContext.ActiveBranchId.HasValue &&
                branches.Any(b => b.Id == _tenantContext.ActiveBranchId.Value))
            {
                branchIds.Add(_tenantContext.ActiveBranchId.Value);
            }

            if (branchIds.Count == 0)
                throw new UnauthorizedAccessException("No authorized branch scope is assigned to this supervisor account.");

            var authBranches = branches.Where(b => branchIds.Contains(b.Id)).ToList();
            var schoolIds = authBranches.Select(b => b.SchoolId).ToHashSet();
            var authSchools = schools.Where(s => schoolIds.Contains(s.Id)).ToList();
            var constraints = activeGrants.Count > 0
                ? await BuildGrantConstraintsAsync(tenantId, activeGrants, ct)
                : new List<ReportingGrantConstraint>();

            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsBranchSupervisorScope = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = isSeniorOrBranchMgr ? "Senior Coordinator" : "HOD",
                AllowedSchoolIds = schoolIds,
                AllowedBranchIds = branchIds,
                AuthorizedSchools = authSchools,
                AuthorizedBranches = authBranches,
                GrantConstraints = constraints
            };
        }

        // 5. SchoolAdmin (read-only within school/branch scope)
        if (isSchoolAdmin)
        {
            var branchIds = activeGrants.Select(g => g.BranchId).ToHashSet();
            var schoolIds = new HashSet<Guid>();

            if (branchIds.Count > 0)
            {
                foreach (var b in branches.Where(b => branchIds.Contains(b.Id)))
                    schoolIds.Add(b.SchoolId);
            }
            else if (_tenantContext.SchoolId.HasValue && schools.Any(s => s.Id == _tenantContext.SchoolId.Value))
            {
                schoolIds.Add(_tenantContext.SchoolId.Value);
                foreach (var b in branches.Where(b => b.SchoolId == _tenantContext.SchoolId.Value))
                    branchIds.Add(b.Id);
            }
            else if (_tenantContext.ActiveBranchId.HasValue && branches.Any(b => b.Id == _tenantContext.ActiveBranchId.Value))
            {
                var br = branches.First(b => b.Id == _tenantContext.ActiveBranchId.Value);
                schoolIds.Add(br.SchoolId);
                branchIds.Add(br.Id);
            }

            if (branchIds.Count == 0)
                throw new UnauthorizedAccessException("No authorized school or campus scope is assigned to this School Admin account.");

            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsSchoolAdminOversight = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "School Admin",
                AllowedSchoolIds = schoolIds,
                AllowedBranchIds = branchIds,
                AuthorizedSchools = schools.Where(s => schoolIds.Contains(s.Id)).ToList(),
                AuthorizedBranches = branches.Where(b => branchIds.Contains(b.Id)).ToList()
            };
        }

        // 6. Coordinator (own workload & own corrective actions only)
        if (isCoordinator)
        {
            var branchIds = activeGrants.Select(g => g.BranchId).ToHashSet();
            if (branchIds.Count == 0 && _tenantContext.ActiveBranchId.HasValue &&
                branches.Any(b => b.Id == _tenantContext.ActiveBranchId.Value))
            {
                branchIds.Add(_tenantContext.ActiveBranchId.Value);
            }

            var authBranches = branchIds.Count > 0
                ? branches.Where(b => branchIds.Contains(b.Id)).ToList()
                : (_tenantContext.SchoolId.HasValue
                    ? branches.Where(b => b.SchoolId == _tenantContext.SchoolId.Value).ToList()
                    : branches);
            var schoolIds = authBranches.Select(b => b.SchoolId).ToHashSet();

            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsCoordinatorOnly = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "Coordinator",
                AllowedSchoolIds = schoolIds,
                AllowedBranchIds = authBranches.Select(b => b.Id).ToHashSet(),
                AuthorizedSchools = schools.Where(s => schoolIds.Contains(s.Id)).ToList(),
                AuthorizedBranches = authBranches
            };
        }

        // 7. Teacher (own released observations & own corrective actions only)
        if (isTeacher)
        {
            var branchIds = activeGrants.Select(g => g.BranchId).ToHashSet();
            if (branchIds.Count == 0 && _tenantContext.ActiveBranchId.HasValue &&
                branches.Any(b => b.Id == _tenantContext.ActiveBranchId.Value))
            {
                branchIds.Add(_tenantContext.ActiveBranchId.Value);
            }

            var authBranches = branchIds.Count > 0
                ? branches.Where(b => branchIds.Contains(b.Id)).ToList()
                : (_tenantContext.SchoolId.HasValue
                    ? branches.Where(b => b.SchoolId == _tenantContext.SchoolId.Value).ToList()
                    : branches);
            var schoolIds = authBranches.Select(b => b.SchoolId).ToHashSet();

            return new ReportingScopeContext
            {
                TenantId = tenantId,
                CurrentUserId = currentUserId,
                IsTeacherOnly = true,
                HasTeacherRole = true,
                RoleDisplay = "Teacher",
                AllowedSchoolIds = schoolIds,
                AllowedBranchIds = authBranches.Select(b => b.Id).ToHashSet(),
                AuthorizedSchools = schools.Where(s => schoolIds.Contains(s.Id)).ToList(),
                AuthorizedBranches = authBranches
            };
        }

        throw new UnauthorizedAccessException("You do not have permission to access school reports.");
    }

    private async Task<ReportingScopeContext> ResolvePlatformAdminScopeAsync(
        Guid currentUserId,
        bool isTeacher,
        CancellationToken ct)
    {
        var supportTenantId = _tenantContext.TenantId;
        var supportSchoolId = _tenantContext.SchoolId;
        var supportBranchId = _tenantContext.ActiveBranchId;

        if (supportTenantId == Guid.Empty && !supportSchoolId.HasValue && !supportBranchId.HasValue)
        {
            return new ReportingScopeContext
            {
                TenantId = Guid.Empty,
                CurrentUserId = currentUserId,
                IsPlatformAdmin = true,
                RequiresSupportContext = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "Platform Admin (No Support Context)"
            };
        }

        // Resolve tenant from support school or branch if TenantId claim was omitted
        if (supportTenantId == Guid.Empty && supportBranchId.HasValue)
        {
            supportTenantId = await _context.Branches.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(b => b.Id == supportBranchId.Value && !b.IsDeleted)
                .Select(b => b.TenantId)
                .FirstOrDefaultAsync(ct);
        }

        if (supportTenantId == Guid.Empty && supportSchoolId.HasValue)
        {
            supportTenantId = await _context.Schools.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == supportSchoolId.Value && !s.IsDeleted)
                .Select(s => s.TenantId)
                .FirstOrDefaultAsync(ct);
        }

        if (supportTenantId == Guid.Empty)
        {
            return new ReportingScopeContext
            {
                TenantId = Guid.Empty,
                CurrentUserId = currentUserId,
                IsPlatformAdmin = true,
                RequiresSupportContext = true,
                HasTeacherRole = isTeacher,
                RoleDisplay = "Platform Admin (Invalid Support Context)"
            };
        }

        var schoolsQuery = _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == supportTenantId && !s.IsDeleted);

        if (supportSchoolId.HasValue)
            schoolsQuery = schoolsQuery.Where(s => s.Id == supportSchoolId.Value);

        var schools = await schoolsQuery.OrderBy(s => s.Name).ToListAsync(ct);
        var schoolIds = schools.Select(s => s.Id).ToHashSet();

        var branchesQuery = _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.TenantId == supportTenantId && !b.IsDeleted && schoolIds.Contains(b.SchoolId));

        if (supportBranchId.HasValue)
            branchesQuery = branchesQuery.Where(b => b.Id == supportBranchId.Value);

        var branches = await branchesQuery.OrderBy(b => b.Name).ToListAsync(ct);
        if (branches.Count == 0 && schools.Count == 0)
        {
            throw new UnauthorizedAccessException("The active Platform Admin support context does not reference a valid school or branch.");
        }

        if (supportBranchId.HasValue)
        {
            schoolIds = branches.Select(b => b.SchoolId).ToHashSet();
            schools = schools.Where(s => schoolIds.Contains(s.Id)).ToList();
        }

        return new ReportingScopeContext
        {
            TenantId = supportTenantId,
            CurrentUserId = currentUserId,
            IsPlatformAdmin = true,
            RequiresSupportContext = false,
            IsOwnerOrOrgWide = !supportSchoolId.HasValue && !supportBranchId.HasValue,
            IsPrincipalScope = supportSchoolId.HasValue && !supportBranchId.HasValue,
            IsBranchSupervisorScope = supportBranchId.HasValue,
            HasTeacherRole = isTeacher,
            RoleDisplay = "Platform Admin (Support Context)",
            AllowedSchoolIds = schoolIds,
            AllowedBranchIds = branches.Select(b => b.Id).ToHashSet(),
            AuthorizedSchools = schools,
            AuthorizedBranches = branches
        };
    }

    private async Task<List<ReportingGrantConstraint>> BuildGrantConstraintsAsync(
        Guid tenantId,
        List<UserScopeGrant> grants,
        CancellationToken ct)
    {
        var branchIds = grants.Select(g => g.BranchId).Distinct().ToList();

        var subjects = await _context.SubjectMasters.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && branchIds.Contains(s.BranchId) && !s.IsDeleted)
            .Select(s => new { s.Id, s.BranchId, s.Name })
            .ToListAsync(ct);

        var grades = await _context.GradeClasses.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && branchIds.Contains(g.BranchId) && !g.IsDeleted)
            .Select(g => new { g.Id, g.BranchId, g.Name })
            .ToListAsync(ct);

        var sections = await _context.ClassSections.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId && branchIds.Contains(s.BranchId) && !s.IsDeleted)
            .Select(s => new { s.Id, s.BranchId, s.SectionName })
            .ToListAsync(ct);

        var constraints = new List<ReportingGrantConstraint>();
        foreach (var g in grants)
        {
            var subj = g.ScopedSubject?.Trim();
            var grd = g.ScopedGrade?.Trim();
            var sec = g.ScopedSection?.Trim();

            bool unrestricted = string.IsNullOrEmpty(subj) && string.IsNullOrEmpty(grd) && string.IsNullOrEmpty(sec);

            constraints.Add(new ReportingGrantConstraint
            {
                BranchId = g.BranchId,
                IsUnrestrictedInBranch = unrestricted,
                ScopedSubjectLower = string.IsNullOrEmpty(subj) ? null : subj.ToLowerInvariant(),
                MatchingSubjectIds = string.IsNullOrEmpty(subj)
                    ? new List<Guid>()
                    : subjects.Where(s => s.BranchId == g.BranchId && string.Equals(s.Name.Trim(), subj, StringComparison.OrdinalIgnoreCase)).Select(s => s.Id).ToList(),
                ScopedGradeLower = string.IsNullOrEmpty(grd) ? null : grd.ToLowerInvariant(),
                MatchingGradeIds = string.IsNullOrEmpty(grd)
                    ? new List<Guid>()
                    : grades.Where(gr => gr.BranchId == g.BranchId && string.Equals(gr.Name.Trim(), grd, StringComparison.OrdinalIgnoreCase)).Select(gr => gr.Id).ToList(),
                ScopedSectionLower = string.IsNullOrEmpty(sec) ? null : sec.ToLowerInvariant(),
                MatchingSectionIds = string.IsNullOrEmpty(sec)
                    ? new List<Guid>()
                    : sections.Where(s => s.BranchId == g.BranchId && string.Equals(s.SectionName.Trim(), sec, StringComparison.OrdinalIgnoreCase)).Select(s => s.Id).ToList()
            });
        }

        // If any branch has an unrestricted grant, drop narrower constraints in that same branch
        var unrestrictedBranches = constraints.Where(c => c.IsUnrestrictedInBranch).Select(c => c.BranchId).ToHashSet();
        if (unrestrictedBranches.Count > 0)
        {
            var simplified = constraints.Where(c => c.IsUnrestrictedInBranch || !unrestrictedBranches.Contains(c.BranchId)).ToList();
            return simplified;
        }

        return constraints;
    }

    private bool IsRolePresent(string roleName)
    {
        return _httpContextAccessor.HttpContext?.User?.IsInRole(roleName) == true;
    }

    public static string ResolveBranchTimeZone(string? branchTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(branchTimeZoneId) ||
            string.Equals(branchTimeZoneId.Trim(), "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return SchoolDateTimeHelper.DefaultTimeZoneId;
        }

        return branchTimeZoneId.Trim();
    }
}
