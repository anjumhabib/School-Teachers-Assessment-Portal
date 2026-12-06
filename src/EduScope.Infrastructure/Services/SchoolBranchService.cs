using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Tenancy;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class SchoolBranchService : ISchoolBranchService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFeatureEntitlementService _entitlementService;

    public SchoolBranchService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFeatureEntitlementService entitlementService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _entitlementService = entitlementService;
    }

    public async Task<IReadOnlyList<SchoolDto>> GetSchoolsAsync(Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        var targetTenantId = ResolveAuthorizedTenantId(tenantId);
        var query = _context.Schools.IgnoreQueryFilters()
            .Where(s => !s.IsDeleted);

        if (targetTenantId.HasValue)
        {
            query = query.Where(s => s.TenantId == targetTenantId.Value);
        }

        var schools = await query
            .Include(s => s.Branches.Where(b => !b.IsDeleted))
            .OrderBy(s => s.Name)
            .ToListAsync(cancellationToken);

        return schools.Select(MapSchoolToDto).ToList();
    }

    public async Task<SchoolDto?> GetSchoolByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .Include(s => s.Branches.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (school == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != school.TenantId)
        {
            return null; // Cross-tenant isolation
        }

        return MapSchoolToDto(school);
    }

    public async Task<SchoolDto> CreateSchoolAsync(CreateSchoolRequest request, CancellationToken cancellationToken = default)
    {
        var targetTenantId = ResolveAuthorizedTenantId(request.TenantId);
        if (!targetTenantId.HasValue || targetTenantId.Value != request.TenantId)
        {
            throw new UnauthorizedAccessException("You are not authorized to create schools in this tenant.");
        }

        // Transactional Quota Check
        await _entitlementService.EnsureWithinQuotaAsync(request.TenantId, LimitKey.MaxSchools, 1, cancellationToken);

        var school = new School
        {
            TenantId = request.TenantId,
            Name = request.Name,
            Code = request.Code.ToUpperInvariant().Trim(),
            LogoUrl = request.LogoUrl,
            IsActive = true
        };

        _context.Schools.Add(school);
        await _context.SaveChangesAsync(cancellationToken);

        return MapSchoolToDto(school);
    }

    public async Task<SchoolDto?> UpdateSchoolAsync(Guid id, UpdateSchoolRequest request, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .Include(s => s.Branches.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (school == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != school.TenantId)
        {
            return null;
        }

        school.Name = request.Name;
        school.LogoUrl = request.LogoUrl;
        school.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return MapSchoolToDto(school);
    }

    public async Task<bool> DeleteSchoolAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (school == null) return false;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != school.TenantId)
        {
            return false;
        }

        // Safe archival
        school.IsActive = false;
        school.IsDeleted = true;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<SchoolDto?> UpdateSchoolApprovalPolicyAsync(Guid id, UpdateSchoolApprovalPolicyRequest request, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .Include(s => s.Branches.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (school == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != school.TenantId)
        {
            return null;
        }

        if (!_tenantContext.IsPlatformAdmin && !_tenantContext.HasRole(SystemRole.Owner) &&
            _tenantContext.HasRole(SystemRole.Principal) && _tenantContext.SchoolId.HasValue && _tenantContext.SchoolId.Value != school.Id)
        {
            throw new UnauthorizedAccessException("You are not authorized to update approval policy for another school.");
        }

        if (!Enum.TryParse<ApprovalMode>(request.ApprovalMode, true, out var mode) || !Enum.IsDefined(mode))
        {
            throw new InvalidOperationException($"Invalid approval mode '{request.ApprovalMode}'. Allowed values: SingleTier, TwoTier.");
        }

        school.ApprovalMode = mode;
        await _context.SaveChangesAsync(cancellationToken);
        return MapSchoolToDto(school);
    }

    public async Task<SchoolDto?> UpdateSchoolReleasePolicyAsync(Guid id, UpdateSchoolReleasePolicyRequest request, CancellationToken cancellationToken = default)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .Include(s => s.Branches.Where(b => !b.IsDeleted))
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (school == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != school.TenantId)
        {
            return null;
        }

        if (!_tenantContext.IsPlatformAdmin && !_tenantContext.HasRole(SystemRole.Owner) &&
            _tenantContext.HasRole(SystemRole.Principal) && _tenantContext.SchoolId.HasValue && _tenantContext.SchoolId.Value != school.Id)
        {
            throw new UnauthorizedAccessException("You are not authorized to update observation release policy for another school.");
        }

        if (!Enum.TryParse<ObservationReleaseMode>(request.ObservationReleaseMode, true, out var mode) || !Enum.IsDefined(mode))
        {
            throw new InvalidOperationException($"Invalid observation release mode '{request.ObservationReleaseMode}'. Allowed values: AutoOnApproval, ManualRelease.");
        }

        school.ObservationReleaseMode = mode;
        await _context.SaveChangesAsync(cancellationToken);
        return MapSchoolToDto(school);
    }

    public async Task<IReadOnlyList<BranchDto>> GetBranchesAsync(Guid? schoolId = null, Guid? tenantId = null, CancellationToken cancellationToken = default)
    {
        var targetTenantId = ResolveAuthorizedTenantId(tenantId);
        var query = _context.Branches.IgnoreQueryFilters()
            .Include(b => b.School)
            .Where(b => !b.IsDeleted);

        if (targetTenantId.HasValue)
        {
            query = query.Where(b => b.TenantId == targetTenantId.Value);
        }

        if (schoolId.HasValue)
        {
            query = query.Where(b => b.SchoolId == schoolId.Value);
        }

        var branches = await query.OrderBy(b => b.Name).ToListAsync(cancellationToken);
        return branches.Select(MapBranchToDto).ToList();
    }

    public async Task<BranchDto?> GetBranchByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.IgnoreQueryFilters()
            .Include(b => b.School)
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, cancellationToken);

        if (branch == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != branch.TenantId)
        {
            return null; // Cross-tenant isolation
        }

        return MapBranchToDto(branch);
    }

    public async Task<BranchDto> CreateBranchAsync(CreateBranchRequest request, CancellationToken cancellationToken = default)
    {
        var targetTenantId = ResolveAuthorizedTenantId(request.TenantId);
        if (!targetTenantId.HasValue || targetTenantId.Value != request.TenantId)
        {
            throw new UnauthorizedAccessException("You are not authorized to create branches in this tenant.");
        }

        var school = await _context.Schools.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == request.SchoolId && s.TenantId == request.TenantId && !s.IsDeleted, cancellationToken);

        if (school == null)
        {
            throw new InvalidOperationException($"Target school '{request.SchoolId}' does not exist or does not belong to the tenant.");
        }

        // Transactional Quota Check
        await _entitlementService.EnsureWithinQuotaAsync(request.TenantId, LimitKey.MaxBranches, 1, cancellationToken);

        var branch = new Branch
        {
            TenantId = request.TenantId,
            SchoolId = request.SchoolId,
            Name = request.Name,
            Code = request.Code.ToUpperInvariant().Trim(),
            Address = request.Address,
            City = request.City,
            Phone = request.Phone,
            Email = request.Email,
            TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Pakistan Standard Time" : request.TimeZoneId,
            IsActive = true
        };

        _context.Branches.Add(branch);
        await _context.SaveChangesAsync(cancellationToken);

        branch.School = school;
        return MapBranchToDto(branch);
    }

    public async Task<BranchDto?> UpdateBranchAsync(Guid id, UpdateBranchRequest request, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.IgnoreQueryFilters()
            .Include(b => b.School)
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, cancellationToken);

        if (branch == null) return null;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != branch.TenantId)
        {
            return null;
        }

        branch.Name = request.Name;
        branch.Address = request.Address;
        branch.City = request.City;
        branch.Phone = request.Phone;
        branch.Email = request.Email;
        branch.TimeZoneId = request.TimeZoneId;
        branch.IsActive = request.IsActive;

        await _context.SaveChangesAsync(cancellationToken);
        return MapBranchToDto(branch);
    }

    public async Task<bool> DeleteBranchAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var branch = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == id && !b.IsDeleted, cancellationToken);

        if (branch == null) return false;

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != branch.TenantId)
        {
            return false;
        }

        // Safe archival
        branch.IsActive = false;
        branch.IsDeleted = true;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    private Guid? ResolveAuthorizedTenantId(Guid? requestedTenantId)
    {
        if (_tenantContext.IsPlatformAdmin)
        {
            return requestedTenantId;
        }

        return _tenantContext.TenantId;
    }

    private static SchoolDto MapSchoolToDto(School s) => new(
        Id: s.Id,
        TenantId: s.TenantId,
        Name: s.Name,
        Code: s.Code,
        LogoUrl: s.LogoUrl,
        IsActive: s.IsActive,
        BranchCount: s.Branches?.Count(b => !b.IsDeleted) ?? 0,
        Branches: s.Branches?.Where(b => !b.IsDeleted).Select(MapBranchToDto).ToList() ?? new List<BranchDto>(),
        ApprovalMode: s.ApprovalMode.ToString(),
        ObservationReleaseMode: s.ObservationReleaseMode.ToString()
    );

    private static BranchDto MapBranchToDto(Branch b) => new(
        Id: b.Id,
        TenantId: b.TenantId,
        SchoolId: b.SchoolId,
        SchoolName: b.School?.Name ?? "School",
        Name: b.Name,
        Code: b.Code,
        Address: b.Address,
        City: b.City,
        Phone: b.Phone,
        Email: b.Email,
        TimeZoneId: b.TimeZoneId,
        IsActive: b.IsActive,
        StudentCount: 0,
        StaffCount: 0
    );
}
