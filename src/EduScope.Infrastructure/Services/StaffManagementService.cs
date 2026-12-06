using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Staff;
using EduScope.Domain.Entities.Identity;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Identity;
using EduScope.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class StaffManagementService : IStaffManagementService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFeatureEntitlementService _entitlementService;

    public StaffManagementService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        UserManager<ApplicationUser> userManager,
        IFeatureEntitlementService entitlementService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _userManager = userManager;
        _entitlementService = entitlementService;
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId != Guid.Empty)
            return _tenantContext.TenantId;

        throw new UnauthorizedAccessException("Active tenant context is required.");
    }

    private static SystemRole ParseRole(string roleStr)
    {
        if (Enum.TryParse<SystemRole>(roleStr, true, out var role))
            return role;
        return SystemRole.Teacher;
    }

    public async Task<IReadOnlyList<StaffDto>> GetStaffListAsync(Guid? branchId = null, string? role = null, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var query = _context.DomainUsers.IgnoreQueryFilters()
            .Include(u => u.TenantMemberships.Where(m => m.TenantId == tenantId && !m.IsDeleted))
            .Include(u => u.ScopeGrants.Where(g => g.TenantId == tenantId && !g.IsDeleted))
                .ThenInclude(g => g.Branch)
            .Where(u => u.TenantMemberships.Any(m => m.TenantId == tenantId && !m.IsDeleted) && !u.IsDeleted);

        if (!string.IsNullOrWhiteSpace(role) && Enum.TryParse<SystemRole>(role, true, out var parsedRole))
        {
            query = query.Where(u => u.TenantMemberships.Any(m => m.TenantId == tenantId && m.PrimaryRole == parsedRole && !m.IsDeleted));
        }

        if (branchId.HasValue)
        {
            query = query.Where(u => u.ScopeGrants.Any(g => g.TenantId == tenantId && g.BranchId == branchId.Value && g.IsActive && !g.IsDeleted));
        }

        var users = await query
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);

        return users.Select(u =>
        {
            var membership = u.TenantMemberships.FirstOrDefault(m => m.TenantId == tenantId && !m.IsDeleted);
            var primaryRole = membership?.PrimaryRole ?? SystemRole.Teacher;
            var activeGrants = u.ScopeGrants.Where(g => g.TenantId == tenantId && g.IsActive && !g.IsDeleted).ToList();
            var branches = activeGrants.Where(g => g.Branch != null).Select(g => g.Branch!.Name).Distinct().ToList();
            var scopeRoles = activeGrants.Select(g => g.Role.ToString()).Distinct().ToList();

            return new StaffDto
            {
                Id = u.Id,
                UserId = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.IsActive,
                Role = primaryRole.ToString(),
                ActiveScopeRoles = scopeRoles,
                AssignedBranches = branches,
                ActiveScopesCount = activeGrants.Count,
                CreatedAtUtc = u.CreatedAtUtc
            };
        }).ToList();
    }

    public async Task<StaffDto?> GetStaffByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var u = await _context.DomainUsers.IgnoreQueryFilters()
            .Include(x => x.TenantMemberships.Where(m => m.TenantId == tenantId && !m.IsDeleted))
            .Include(x => x.ScopeGrants.Where(g => g.TenantId == tenantId && !g.IsDeleted))
                .ThenInclude(g => g.Branch)
            .FirstOrDefaultAsync(x => x.Id == userId && !x.IsDeleted, cancellationToken);

        if (u == null) return null;

        var membership = u.TenantMemberships.FirstOrDefault(m => m.TenantId == tenantId && !m.IsDeleted);
        if (membership == null && !_tenantContext.IsPlatformAdmin) return null;

        var primaryRole = membership?.PrimaryRole ?? SystemRole.Teacher;
        var activeGrants = u.ScopeGrants.Where(g => g.TenantId == tenantId && g.IsActive && !g.IsDeleted).ToList();
        var branches = activeGrants.Where(g => g.Branch != null).Select(g => g.Branch!.Name).Distinct().ToList();

        return new StaffDto
        {
            Id = u.Id,
            UserId = u.Id,
            FullName = u.FullName,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber,
            IsActive = u.IsActive,
            Role = primaryRole.ToString(),
            AssignedBranches = branches,
            ActiveScopesCount = activeGrants.Count,
            CreatedAtUtc = u.CreatedAtUtc
        };
    }

    public async Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        // Check user limit quota
        await _entitlementService.EnsureWithinQuotaAsync(tenantId, LimitKey.MaxActiveUsers, 1, cancellationToken);

        var systemRole = ParseRole(request.Role);
        var existingIdentityUser = await _userManager.FindByEmailAsync(request.Email.Trim());
        ApplicationUser appUser;

        if (existingIdentityUser == null)
        {
            appUser = new ApplicationUser
            {
                UserName = request.Email.Trim().ToLowerInvariant(),
                Email = request.Email.Trim().ToLowerInvariant(),
                FullName = request.FullName.Trim(),
                PhoneNumber = request.PhoneNumber?.Trim(),
                CurrentTenantId = tenantId,
                CurrentSchoolId = request.SchoolId,
                CurrentBranchId = request.BranchId,
                EmailConfirmed = true
            };

            var pwd = !string.IsNullOrWhiteSpace(request.Password) ? request.Password : "Password123!";
            var createResult = await _userManager.CreateAsync(appUser, pwd);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create user account: {errors}");
            }

            await _userManager.AddToRoleAsync(appUser, systemRole.ToString());
        }
        else
        {
            appUser = existingIdentityUser;
        }

        // Domain User
        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == appUser.Id, cancellationToken);

        if (domainUser == null)
        {
            domainUser = new User
            {
                Id = appUser.Id,
                Email = appUser.Email ?? request.Email.Trim(),
                FullName = request.FullName.Trim(),
                PhoneNumber = request.PhoneNumber?.Trim(),
                IsActive = true
            };
            _context.DomainUsers.Add(domainUser);
        }

        // Membership
        var existingMembership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == appUser.Id && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (existingMembership == null)
        {
            var membership = new UserTenantMembership
            {
                UserId = appUser.Id,
                TenantId = tenantId,
                PrimaryRole = systemRole,
                IsActive = true
            };
            _context.UserTenantMemberships.Add(membership);
        }

        // Initial Scope Grant if branch is provided
        if (request.BranchId.HasValue && request.BranchId.Value != Guid.Empty)
        {
            var branch = await _context.Branches.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.Id == request.BranchId.Value && b.TenantId == tenantId && !b.IsDeleted, cancellationToken);

            if (branch != null)
            {
                var grant = new UserScopeGrant
                {
                    UserId = appUser.Id,
                    TenantId = tenantId,
                    SchoolId = branch.SchoolId,
                    BranchId = branch.Id,
                    Role = systemRole,
                    IsActive = true
                };
                _context.UserScopeGrants.Add(grant);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStaffByIdAsync(appUser.Id, cancellationToken))!;
    }

    public async Task<StaffDto> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);

        if (domainUser == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found.");

        domainUser.FullName = request.FullName.Trim();
        domainUser.PhoneNumber = request.PhoneNumber?.Trim();
        domainUser.IsActive = request.IsActive;

        var systemRole = ParseRole(request.Role);
        var membership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (membership != null)
        {
            membership.PrimaryRole = systemRole;
            membership.IsActive = request.IsActive;
        }

        // Sync with Identity
        var identityUser = await _userManager.FindByIdAsync(userId.ToString());
        if (identityUser != null)
        {
            identityUser.FullName = request.FullName.Trim();
            identityUser.PhoneNumber = request.PhoneNumber?.Trim();
            identityUser.IsActive = request.IsActive;
            await _userManager.UpdateAsync(identityUser);

            var currentIdentityRoles = await _userManager.GetRolesAsync(identityUser);
            var targetRoleName = systemRole.ToString();
            if (!currentIdentityRoles.Contains(targetRoleName) || currentIdentityRoles.Count != 1)
            {
                if (currentIdentityRoles.Count > 0)
                {
                    await _userManager.RemoveFromRolesAsync(identityUser, currentIdentityRoles);
                }
                await _userManager.AddToRoleAsync(identityUser, targetRoleName);
            }
        }

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStaffByIdAsync(userId, cancellationToken))!;
    }

    public async Task<IReadOnlyList<UserScopeGrantDto>> GetScopeGrantsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var grants = await _context.UserScopeGrants.IgnoreQueryFilters()
            .Include(g => g.School)
            .Include(g => g.Branch)
            .Where(g => g.UserId == userId && g.TenantId == tenantId && !g.IsDeleted)
            .OrderBy(g => g.Branch != null ? g.Branch.Name : string.Empty)
            .ToListAsync(cancellationToken);

        return grants.Select(g => new UserScopeGrantDto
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
    }

    public async Task<UserScopeGrantDto> CreateScopeGrantAsync(CreateScopeGrantRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var branch = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId && b.TenantId == tenantId && !b.IsDeleted, cancellationToken);

        if (branch == null)
            throw new KeyNotFoundException($"Branch with ID {request.BranchId} not found in this organization.");

        var systemRole = ParseRole(request.Role);
        var normalizedGrade = string.IsNullOrWhiteSpace(request.ScopedGrade) ? null : request.ScopedGrade.Trim();
        var normalizedSection = string.IsNullOrWhiteSpace(request.ScopedSection) ? null : request.ScopedSection.Trim().ToUpperInvariant();
        var normalizedSubject = string.IsNullOrWhiteSpace(request.ScopedSubject) ? null : request.ScopedSubject.Trim();

        bool duplicateExists = await _context.UserScopeGrants.IgnoreQueryFilters()
            .AnyAsync(g => g.UserId == request.UserId
                        && g.TenantId == tenantId
                        && g.BranchId == branch.Id
                        && g.Role == systemRole
                        && g.ScopedGrade == normalizedGrade
                        && g.ScopedSection == normalizedSection
                        && g.ScopedSubject == normalizedSubject
                        && g.IsActive
                        && !g.IsDeleted, cancellationToken);

        if (duplicateExists)
        {
            throw new InvalidOperationException($"An identical active '{systemRole}' scope grant already exists for this user.");
        }

        var grant = new UserScopeGrant
        {
            UserId = request.UserId,
            TenantId = tenantId,
            SchoolId = branch.SchoolId,
            BranchId = branch.Id,
            Role = systemRole,
            ScopedGrade = normalizedGrade,
            ScopedSection = normalizedSection,
            ScopedSubject = normalizedSubject,
            EffectiveFromUtc = request.EffectiveFromUtc,
            EffectiveToUtc = request.EffectiveToUtc,
            IsActive = true
        };

        _context.UserScopeGrants.Add(grant);
        await _context.SaveChangesAsync(cancellationToken);

        var school = await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == branch.SchoolId, cancellationToken);

        return new UserScopeGrantDto
        {
            Id = grant.Id,
            UserId = grant.UserId,
            TenantId = grant.TenantId,
            SchoolId = grant.SchoolId,
            SchoolName = school?.Name ?? string.Empty,
            BranchId = grant.BranchId,
            BranchName = branch.Name,
            Role = grant.Role.ToString(),
            ScopedGrade = grant.ScopedGrade,
            ScopedSection = grant.ScopedSection,
            ScopedSubject = grant.ScopedSubject,
            EffectiveFromUtc = grant.EffectiveFromUtc,
            EffectiveToUtc = grant.EffectiveToUtc,
            IsActive = grant.IsActive,
            CreatedAtUtc = grant.CreatedAtUtc
        };
    }

    public async Task<bool> RevokeScopeGrantAsync(Guid grantId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();

        var grant = await _context.UserScopeGrants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == grantId && g.TenantId == tenantId && !g.IsDeleted, cancellationToken);

        if (grant == null) return false;

        grant.IsActive = false;
        grant.IsDeleted = true;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
