using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Staff;
using EduScope.Domain.Entities.Audit;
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
    private readonly IAuditService? _auditService;

    public StaffManagementService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        UserManager<ApplicationUser> userManager,
        IFeatureEntitlementService entitlementService,
        IAuditService? auditService = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _userManager = userManager;
        _entitlementService = entitlementService;
        _auditService = auditService;
    }

    private bool IsVerifiedPlatformAdmin()
    {
        if (!_tenantContext.IsPlatformAdmin || !_tenantContext.UserId.HasValue)
            return false;

        var uid = _tenantContext.UserId.Value;
        return _context.Users.AsNoTracking()
            .Any(u => u.Id == uid && u.IsPlatformAdmin && u.IsActive);
    }

    private Guid ResolveTenantId()
    {
        if (_tenantContext.TenantId != Guid.Empty)
            return _tenantContext.TenantId;

        if (IsVerifiedPlatformAdmin())
        {
            if (_tenantContext.ActiveBranchId.HasValue)
            {
                var branchTenantId = _context.Branches.IgnoreQueryFilters().AsNoTracking()
                    .Where(b => b.Id == _tenantContext.ActiveBranchId.Value && !b.IsDeleted)
                    .Select(b => b.TenantId)
                    .FirstOrDefault();
                if (branchTenantId != Guid.Empty)
                    return branchTenantId;
            }

            if (_tenantContext.SchoolId.HasValue)
            {
                var schoolTenantId = _context.Schools.IgnoreQueryFilters().AsNoTracking()
                    .Where(s => s.Id == _tenantContext.SchoolId.Value && !s.IsDeleted)
                    .Select(s => s.TenantId)
                    .FirstOrDefault();
                if (schoolTenantId != Guid.Empty)
                    return schoolTenantId;
            }
        }

        throw new UnauthorizedAccessException("Active tenant support context is required.");
    }

    private List<string> GetActorRoles()
    {
        var verifiedPlatformAdmin = IsVerifiedPlatformAdmin();
        var roles = Enum.GetValues<SystemRole>()
            .Where(r => r != SystemRole.PlatformAdmin && _tenantContext.HasRole(r))
            .Select(r => r.ToString())
            .ToList();

        if (verifiedPlatformAdmin)
        {
            roles.Add(nameof(SystemRole.PlatformAdmin));
        }

        return roles;
    }

    private Guid ResolveActorUserId()
    {
        return _tenantContext.UserId ?? Guid.Empty;
    }

    private void EnsureCanManageStaff()
    {
        var actorRoles = GetActorRoles();
        if (!StaffManagementRules.IsAuthorizedStaffManager(actorRoles))
        {
            throw new UnauthorizedAccessException("You are not authorized to manage staff accounts.");
        }
    }

    private static void EnsureGlobalIdentityOwnership(ApplicationUser identityUser, Guid tenantId)
    {
        if (!identityUser.CurrentTenantId.HasValue || identityUser.CurrentTenantId.Value != tenantId)
        {
            throw new KeyNotFoundException($"Staff member with ID {identityUser.Id} not found in this organization.");
        }
    }

    private async Task EnsureBranchManagerScopeAsync(Guid targetUserId, Guid tenantId, CancellationToken cancellationToken)
    {
        var actorRoles = GetActorRoles();
        var hasOrgWideAdmin = actorRoles.Any(r =>
            string.Equals(r, nameof(SystemRole.PlatformAdmin), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.Owner), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.Principal), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.AcademicHead), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.SchoolAdmin), StringComparison.OrdinalIgnoreCase));

        if (hasOrgWideAdmin)
            return;

        // BranchManager: must have an active branch context matching target user's scope or primary branch
        var branchId = _tenantContext.ActiveBranchId;
        if (!branchId.HasValue)
        {
            throw new UnauthorizedAccessException("Branch context is required for Branch Manager staff operations.");
        }

        var targetInBranch = await _context.UserScopeGrants.IgnoreQueryFilters()
            .AnyAsync(g => g.UserId == targetUserId && g.TenantId == tenantId && g.BranchId == branchId.Value && g.IsActive && !g.IsDeleted, cancellationToken);

        if (!targetInBranch)
        {
            var identityUser = await _userManager.FindByIdAsync(targetUserId.ToString());
            if (identityUser?.CurrentBranchId != branchId.Value)
            {
                throw new UnauthorizedAccessException("Branch Managers can only manage staff within their assigned branch.");
            }
        }
    }

    private async Task<(int otherAdmins, int otherPrincipalsOrOwners)> CountOtherActiveAdminsAsync(
        Guid tenantId,
        Guid excludeUserId,
        CancellationToken cancellationToken)
    {
        var activeAdminMemberships = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .Include(m => m.User)
            .Where(m => m.TenantId == tenantId
                        && m.UserId != excludeUserId
                        && m.IsActive
                        && !m.IsDeleted
                        && m.User != null
                        && m.User.IsActive
                        && !m.User.IsDeleted
                        && (m.PrimaryRole == SystemRole.Owner || m.PrimaryRole == SystemRole.Principal || m.PrimaryRole == SystemRole.SchoolAdmin))
            .Select(m => m.PrimaryRole)
            .ToListAsync(cancellationToken);

        var otherAdmins = activeAdminMemberships.Count;
        var otherPrincipalsOrOwners = activeAdminMemberships.Count(r => StaffManagementRules.PrincipalOrOwnerRoles.Contains(r));
        return (otherAdmins, otherPrincipalsOrOwners);
    }

    private void AddAuditLog(
        Guid tenantId,
        string action,
        Guid targetUserId,
        object? oldValues,
        object? newValues,
        Guid? schoolId = null,
        Guid? branchId = null)
    {
        if (_auditService != null)
        {
            _auditService.Stage(new AuditEntryRequest
            {
                TenantId = tenantId,
                SchoolId = schoolId ?? _tenantContext.SchoolId,
                BranchId = branchId ?? _tenantContext.ActiveBranchId,
                Action = action,
                Category = "Staff",
                EntityType = "StaffAccount",
                EntityId = targetUserId.ToString(),
                Outcome = action.EndsWith("Failed", StringComparison.OrdinalIgnoreCase) ? "Failed" : "Succeeded",
                Summary = action switch
                {
                    "Staff.Created" => "Created a new staff account.",
                    "Staff.ProfileUpdated" => "Updated staff account profile details.",
                    "Staff.RoleChanged" => "Updated staff account role and revoked prior sessions.",
                    "Staff.Reactivated" => "Reactivated staff account.",
                    "Staff.Deactivated" => "Deactivated staff account and revoked active sessions.",
                    "Staff.PasswordResetRequested" => "Initiated staff password reset.",
                    "Staff.PasswordResetCompleted" => "Completed staff password reset and revoked prior sessions.",
                    "Staff.PasswordResetFailed" => "Staff password reset attempt failed.",
                    "Staff.ScopeGranted" => "Granted campus/academic scope to staff member.",
                    "Staff.ScopeRevoked" => "Revoked campus/academic scope from staff member.",
                    _ => $"Performed {action} on staff account."
                },
                OldValues = oldValues,
                NewValues = newValues
            });
            return;
        }

        var oldJson = oldValues is IDictionary<string, object?> oldDict
            ? StaffManagementRules.SerializeRedactedAuditValues(oldDict)
            : null;

        var newJson = newValues is IDictionary<string, object?> newDict
            ? StaffManagementRules.SerializeRedactedAuditValues(newDict)
            : null;

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            SchoolId = schoolId ?? _tenantContext.SchoolId,
            BranchId = branchId ?? _tenantContext.ActiveBranchId,
            UserId = _tenantContext.UserId,
            UserEmail = _tenantContext.UserEmail,
            Action = action,
            Category = "Staff",
            EntityType = "StaffAccount",
            EntityId = targetUserId.ToString(),
            OldValuesJson = oldJson,
            NewValuesJson = newJson,
            TimestampUtc = DateTime.UtcNow
        });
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

        var userIds = users.Select(u => u.Id).ToList();

        var taskCounts = await _context.TaskOccurrences.IgnoreQueryFilters()
            .Where(t => t.TenantId == tenantId && !t.IsDeleted && userIds.Contains(t.AssigneeUserId)
                        && t.Status != TaskOccurrenceStatus.Approved && t.Status != TaskOccurrenceStatus.Cancelled)
            .GroupBy(t => t.AssigneeUserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

        var actionCounts = await _context.CorrectiveActions.IgnoreQueryFilters()
            .Where(a => a.TenantId == tenantId && !a.IsDeleted && userIds.Contains(a.AssignedToUserId)
                        && a.Status != ActionStatus.Closed && a.Status != ActionStatus.Cancelled && a.Status != ActionStatus.Resolved)
            .GroupBy(a => a.AssignedToUserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

        var planCounts = await _context.AssignmentPlans.IgnoreQueryFilters()
            .Where(p => p.TenantId == tenantId && !p.IsDeleted && p.IsActive && userIds.Contains(p.AssigneeUserId))
            .GroupBy(p => p.AssigneeUserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, cancellationToken);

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
                IsActive = u.IsActive && (membership?.IsActive ?? true),
                Role = primaryRole.ToString(),
                ActiveScopeRoles = scopeRoles,
                AssignedBranches = branches,
                ActiveScopesCount = activeGrants.Count,
                OutstandingTaskCount = taskCounts.GetValueOrDefault(u.Id),
                OutstandingActionCount = actionCounts.GetValueOrDefault(u.Id),
                ActiveAssignmentPlanCount = planCounts.GetValueOrDefault(u.Id),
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
        if (membership == null) return null;

        var primaryRole = membership.PrimaryRole;
        var activeGrants = u.ScopeGrants.Where(g => g.TenantId == tenantId && g.IsActive && !g.IsDeleted).ToList();
        var branches = activeGrants.Where(g => g.Branch != null).Select(g => g.Branch!.Name).Distinct().ToList();
        var scopeRoles = activeGrants.Select(g => g.Role.ToString()).Distinct().ToList();

        var outstandingTasks = await _context.TaskOccurrences.IgnoreQueryFilters()
            .CountAsync(t => t.TenantId == tenantId && !t.IsDeleted && t.AssigneeUserId == userId
                             && t.Status != TaskOccurrenceStatus.Approved && t.Status != TaskOccurrenceStatus.Cancelled, cancellationToken);

        var outstandingActions = await _context.CorrectiveActions.IgnoreQueryFilters()
            .CountAsync(a => a.TenantId == tenantId && !a.IsDeleted && a.AssignedToUserId == userId
                             && a.Status != ActionStatus.Closed && a.Status != ActionStatus.Cancelled && a.Status != ActionStatus.Resolved, cancellationToken);

        var activePlans = await _context.AssignmentPlans.IgnoreQueryFilters()
            .CountAsync(p => p.TenantId == tenantId && !p.IsDeleted && p.IsActive && p.AssigneeUserId == userId, cancellationToken);

        return new StaffDto
        {
            Id = u.Id,
            UserId = u.Id,
            FullName = u.FullName,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber,
            IsActive = u.IsActive && membership.IsActive,
            Role = primaryRole.ToString(),
            ActiveScopeRoles = scopeRoles,
            AssignedBranches = branches,
            ActiveScopesCount = activeGrants.Count,
            OutstandingTaskCount = outstandingTasks,
            OutstandingActionCount = outstandingActions,
            ActiveAssignmentPlanCount = activePlans,
            CreatedAtUtc = u.CreatedAtUtc
        };
    }

    public async Task<StaffDto> CreateStaffAsync(CreateStaffRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        EnsureCanManageStaff();

        var profileErrors = StaffManagementRules.ValidateProfileFields(request.FullName, request.Email, request.PhoneNumber, requireEmail: true);
        if (profileErrors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", profileErrors));
        }

        var systemRole = StaffManagementRules.ParseValidRole(request.Role);
        var actorRoles = GetActorRoles();
        StaffManagementRules.ValidateRoleAssignment(
            ResolveActorUserId(),
            actorRoles,
            Guid.Empty,
            systemRole,
            systemRole,
            targetIsPlatformAdmin: false);

        // Check user limit quota
        await _entitlementService.EnsureWithinQuotaAsync(tenantId, LimitKey.MaxActiveUsers, 1, cancellationToken);

        var trimmedEmail = request.Email.Trim();
        var lowerEmail = trimmedEmail.ToLowerInvariant();
        var existingByEmail = await _userManager.FindByEmailAsync(trimmedEmail);
        var existingByName = await _userManager.FindByNameAsync(trimmedEmail);

        if (existingByEmail != null || existingByName != null)
        {
            throw new InvalidOperationException("An account with this email address already exists.");
        }

        // BranchManager: must create within their assigned branch
        var actorRolesForBranch = GetActorRoles();
        var isOrgWideAdmin = actorRolesForBranch.Any(r =>
            string.Equals(r, nameof(SystemRole.PlatformAdmin), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.Owner), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.Principal), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.AcademicHead), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, nameof(SystemRole.SchoolAdmin), StringComparison.OrdinalIgnoreCase));
        if (!isOrgWideAdmin && _tenantContext.ActiveBranchId.HasValue && request.BranchId != _tenantContext.ActiveBranchId.Value)
        {
            throw new UnauthorizedAccessException("Branch Managers can only create staff within their assigned branch.");
        }

        var appUser = new ApplicationUser
        {
            UserName = lowerEmail,
            Email = lowerEmail,
            FullName = request.FullName.Trim(),
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            CurrentTenantId = tenantId,
            CurrentSchoolId = request.SchoolId,
            CurrentBranchId = request.BranchId,
            EmailConfirmed = true,
            IsActive = true
        };

        var pwd = !string.IsNullOrWhiteSpace(request.Password) ? request.Password : "Password123!";
        var createResult = await _userManager.CreateAsync(appUser, pwd);
        if (!createResult.Succeeded)
        {
            var isDuplicate = createResult.Errors.Any(e =>
                e.Code.Contains("Duplicate", StringComparison.OrdinalIgnoreCase));
            if (isDuplicate)
            {
                throw new InvalidOperationException("An account with this email address already exists.");
            }
            var errors = string.Join(", ", createResult.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create user account: {errors}");
        }

        await _userManager.AddToRoleAsync(appUser, systemRole.ToString());

        // Domain User
        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == appUser.Id, cancellationToken);

        if (domainUser == null)
        {
            domainUser = new User
            {
                Id = appUser.Id,
                Email = appUser.Email ?? lowerEmail,
                FullName = request.FullName.Trim(),
                PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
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

        AddAuditLog(tenantId, "Staff.Created", appUser.Id, null, new Dictionary<string, object?>
        {
            ["FullName"] = domainUser.FullName,
            ["Email"] = domainUser.Email,
            ["PrimaryRole"] = systemRole.ToString()
        });

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStaffByIdAsync(appUser.Id, cancellationToken))!;
    }

    public async Task<StaffDto> UpdateStaffAsync(Guid userId, UpdateStaffRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        EnsureCanManageStaff();

        var profileErrors = StaffManagementRules.ValidateProfileFields(request.FullName, request.Email, request.PhoneNumber, requireEmail: false);
        if (profileErrors.Count > 0)
        {
            throw new InvalidOperationException(string.Join(" ", profileErrors));
        }

        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);

        if (domainUser == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found.");

        var membership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (membership == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found in this organization.");

        await EnsureBranchManagerScopeAsync(userId, tenantId, cancellationToken);

        var identityUser = await _userManager.FindByIdAsync(userId.ToString());
        if (identityUser == null)
            throw new KeyNotFoundException($"Identity account for staff member {userId} not found.");

        EnsureGlobalIdentityOwnership(identityUser, tenantId);

        var actorUserId = ResolveActorUserId();
        var actorRoles = GetActorRoles();
        var targetIsPlatformAdmin = identityUser.IsPlatformAdmin;
        var currentRole = membership.PrimaryRole;
        var requestedRole = string.IsNullOrWhiteSpace(request.Role)
            ? currentRole
            : StaffManagementRules.ParseValidRole(request.Role);

        // Validate role change & elevation rules
        StaffManagementRules.ValidateRoleAssignment(
            actorUserId,
            actorRoles,
            userId,
            currentRole,
            requestedRole,
            targetIsPlatformAdmin);

        var roleChanged = currentRole != requestedRole;
        var currentIsActive = domainUser.IsActive && membership.IsActive && identityUser.IsActive;
        var statusChanged = currentIsActive != request.IsActive;

        // If demoting out of admin/principal roles or deactivating, enforce last-admin guard
        if (statusChanged || (roleChanged && StaffManagementRules.TenantAdminRoles.Contains(currentRole) && !StaffManagementRules.TenantAdminRoles.Contains(requestedRole)))
        {
            var (otherAdmins, otherPrincipalsOrOwners) = await CountOtherActiveAdminsAsync(tenantId, userId, cancellationToken);

            if (statusChanged)
            {
                StaffManagementRules.ValidateAccountStatusChange(
                    actorUserId,
                    actorRoles,
                    userId,
                    currentRole,
                    targetIsPlatformAdmin,
                    currentIsActive,
                    request.IsActive,
                    otherAdmins,
                    otherPrincipalsOrOwners);
            }

            if (roleChanged && currentIsActive)
            {
                if (StaffManagementRules.TenantAdminRoles.Contains(currentRole) && !StaffManagementRules.TenantAdminRoles.Contains(requestedRole) && otherAdmins <= 0)
                {
                    throw new InvalidOperationException("Cannot change the role of the last active administrator in this organization.");
                }
                if (StaffManagementRules.PrincipalOrOwnerRoles.Contains(currentRole) && !StaffManagementRules.PrincipalOrOwnerRoles.Contains(requestedRole) && otherPrincipalsOrOwners <= 0)
                {
                    throw new InvalidOperationException("Cannot change the role of the last active Principal or Owner in this organization.");
                }
            }
        }

        // Email update validation & uniqueness check
        var normalizedEmail = string.IsNullOrWhiteSpace(request.Email)
            ? identityUser.Email ?? domainUser.Email
            : request.Email.Trim().ToLowerInvariant();
        var emailChanged = !string.Equals(identityUser.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase);

        if (emailChanged)
        {
            var existingByEmail = await _userManager.FindByEmailAsync(normalizedEmail);
            if (existingByEmail != null && existingByEmail.Id != userId)
            {
                throw new InvalidOperationException("An account with this email address already exists.");
            }

            var existingByName = await _userManager.FindByNameAsync(normalizedEmail);
            if (existingByName != null && existingByName.Id != userId)
            {
                throw new InvalidOperationException("An account with this email/username already exists.");
            }
        }

        var oldFullName = domainUser.FullName;
        var oldEmail = domainUser.Email;
        var oldPhone = domainUser.PhoneNumber;

        domainUser.FullName = request.FullName.Trim();
        domainUser.Email = normalizedEmail;
        domainUser.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        domainUser.IsActive = request.IsActive;

        membership.PrimaryRole = requestedRole;
        membership.IsActive = request.IsActive;

        // Sync Identity user
        identityUser.FullName = domainUser.FullName;
        identityUser.PhoneNumber = domainUser.PhoneNumber;
        identityUser.IsActive = request.IsActive;

        if (emailChanged)
        {
            var emailRes = await _userManager.SetEmailAsync(identityUser, normalizedEmail);
            if (!emailRes.Succeeded)
            {
                throw new InvalidOperationException(string.Join(", ", emailRes.Errors.Select(e => e.Description)));
            }
            var userRes = await _userManager.SetUserNameAsync(identityUser, normalizedEmail);
            if (!userRes.Succeeded)
            {
                throw new InvalidOperationException(string.Join(", ", userRes.Errors.Select(e => e.Description)));
            }
            identityUser.EmailConfirmed = true;
        }

        var updateRes = await _userManager.UpdateAsync(identityUser);
        if (!updateRes.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", updateRes.Errors.Select(e => e.Description)));
        }

        // Sync AspNetUserRoles without modifying UserScopeGrants
        var currentIdentityRoles = await _userManager.GetRolesAsync(identityUser);
        var targetRoleName = requestedRole.ToString();
        if (!currentIdentityRoles.Contains(targetRoleName) || currentIdentityRoles.Count != 1)
        {
            if (currentIdentityRoles.Count > 0)
            {
                await _userManager.RemoveFromRolesAsync(identityUser, currentIdentityRoles);
            }
            await _userManager.AddToRoleAsync(identityUser, targetRoleName);
        }

        // Revoke existing sessions immediately if role, active status, or email changed
        if (roleChanged || statusChanged || emailChanged)
        {
            await _userManager.UpdateSecurityStampAsync(identityUser);
        }

        var profileChanged = !string.Equals(oldFullName, domainUser.FullName, StringComparison.Ordinal) ||
                             !string.Equals(oldEmail, domainUser.Email, StringComparison.OrdinalIgnoreCase) ||
                             !string.Equals(oldPhone, domainUser.PhoneNumber, StringComparison.Ordinal);

        if (profileChanged)
        {
            AddAuditLog(tenantId, "Staff.ProfileUpdated", userId,
                new Dictionary<string, object?> { ["FullName"] = oldFullName, ["Email"] = oldEmail, ["PhoneNumber"] = oldPhone },
                new Dictionary<string, object?> { ["FullName"] = domainUser.FullName, ["Email"] = domainUser.Email, ["PhoneNumber"] = domainUser.PhoneNumber });
        }

        if (roleChanged)
        {
            AddAuditLog(tenantId, "Staff.RoleChanged", userId,
                new Dictionary<string, object?> { ["PrimaryRole"] = currentRole.ToString() },
                new Dictionary<string, object?> { ["PrimaryRole"] = requestedRole.ToString(), ["SessionsRevoked"] = true });
        }

        if (statusChanged)
        {
            AddAuditLog(tenantId, request.IsActive ? "Staff.Reactivated" : "Staff.Deactivated", userId,
                new Dictionary<string, object?> { ["IsActive"] = currentIsActive },
                new Dictionary<string, object?> { ["IsActive"] = request.IsActive, ["SessionsRevoked"] = true });
        }

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStaffByIdAsync(userId, cancellationToken))!;
    }

    public Task<StaffDto> ActivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default)
    {
        return SetStaffActiveStateAsync(userId, newIsActive: true, request?.Reason, cancellationToken);
    }

    public Task<StaffDto> DeactivateStaffAsync(Guid userId, StaffStatusChangeRequest? request = null, CancellationToken cancellationToken = default)
    {
        return SetStaffActiveStateAsync(userId, newIsActive: false, request?.Reason, cancellationToken);
    }

    private async Task<StaffDto> SetStaffActiveStateAsync(Guid userId, bool newIsActive, string? reason, CancellationToken cancellationToken)
    {
        var tenantId = ResolveTenantId();
        EnsureCanManageStaff();

        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);

        if (domainUser == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found.");

        var membership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (membership == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found in this organization.");

        await EnsureBranchManagerScopeAsync(userId, tenantId, cancellationToken);

        var identityUser = await _userManager.FindByIdAsync(userId.ToString());
        if (identityUser == null)
            throw new KeyNotFoundException($"Identity account for staff member {userId} not found.");

        EnsureGlobalIdentityOwnership(identityUser, tenantId);

        var currentlyActive = domainUser.IsActive && membership.IsActive && identityUser.IsActive;
        var (otherAdmins, otherPrincipalsOrOwners) = await CountOtherActiveAdminsAsync(tenantId, userId, cancellationToken);

        StaffManagementRules.ValidateAccountStatusChange(
            ResolveActorUserId(),
            GetActorRoles(),
            userId,
            membership.PrimaryRole,
            identityUser.IsPlatformAdmin,
            currentlyActive,
            newIsActive,
            otherAdmins,
            otherPrincipalsOrOwners);

        if (currentlyActive == newIsActive)
        {
            return (await GetStaffByIdAsync(userId, cancellationToken))!;
        }

        domainUser.IsActive = newIsActive;
        membership.IsActive = newIsActive;
        identityUser.IsActive = newIsActive;

        var updateRes = await _userManager.UpdateAsync(identityUser);
        if (!updateRes.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", updateRes.Errors.Select(e => e.Description)));
        }

        await _userManager.UpdateSecurityStampAsync(identityUser);

        AddAuditLog(tenantId, newIsActive ? "Staff.Reactivated" : "Staff.Deactivated", userId,
            new Dictionary<string, object?> { ["IsActive"] = currentlyActive },
            new Dictionary<string, object?>
            {
                ["IsActive"] = newIsActive,
                ["Reason"] = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
                ["SessionsRevoked"] = true
            });

        await _context.SaveChangesAsync(cancellationToken);

        return (await GetStaffByIdAsync(userId, cancellationToken))!;
    }

    public async Task<AdminPasswordResetLinkResponse> RequestPasswordResetAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        EnsureCanManageStaff();

        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);

        if (domainUser == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found.");

        var membership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (membership == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found in this organization.");

        await EnsureBranchManagerScopeAsync(userId, tenantId, cancellationToken);

        var identityUser = await _userManager.FindByIdAsync(userId.ToString());
        if (identityUser == null)
            throw new KeyNotFoundException($"Identity account for staff member {userId} not found.");

        EnsureGlobalIdentityOwnership(identityUser, tenantId);

        var isActive = domainUser.IsActive && membership.IsActive && identityUser.IsActive;
        StaffManagementRules.ValidatePasswordResetEligibility(
            GetActorRoles(),
            membership.PrimaryRole,
            identityUser.IsPlatformAdmin,
            isActive);

        var token = await _userManager.GeneratePasswordResetTokenAsync(identityUser);

        AddAuditLog(tenantId, "Staff.PasswordResetRequested", userId, null,
            new Dictionary<string, object?>
            {
                ["TargetEmail"] = identityUser.Email,
                ["Method"] = "SingleUseIdentityResetLink"
            });

        await _context.SaveChangesAsync(cancellationToken);

        return new AdminPasswordResetLinkResponse
        {
            UserId = userId,
            UserEmail = identityUser.Email ?? domainUser.Email,
            ResetToken = token,
            ResetUrlPath = $"/auth/reset-password?userId={userId}&token={Uri.EscapeDataString(token)}",
            Notice = "Email delivery is not enabled yet. Copy this single-use reset link and share it securely with the staff member. It expires automatically and works only once."
        };
    }

    public async Task AdminResetPasswordAsync(Guid userId, AdminSetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var tenantId = ResolveTenantId();
        EnsureCanManageStaff();

        if (string.IsNullOrWhiteSpace(request.NewPassword))
        {
            throw new InvalidOperationException("New password is required.");
        }

        var domainUser = await _context.DomainUsers.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);

        if (domainUser == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found.");

        var membership = await _context.UserTenantMemberships.IgnoreQueryFilters()
            .FirstOrDefaultAsync(m => m.UserId == userId && m.TenantId == tenantId && !m.IsDeleted, cancellationToken);

        if (membership == null)
            throw new KeyNotFoundException($"Staff member with ID {userId} not found in this organization.");

        await EnsureBranchManagerScopeAsync(userId, tenantId, cancellationToken);

        var identityUser = await _userManager.FindByIdAsync(userId.ToString());
        if (identityUser == null)
            throw new KeyNotFoundException($"Identity account for staff member {userId} not found.");

        EnsureGlobalIdentityOwnership(identityUser, tenantId);

        var isActive = domainUser.IsActive && membership.IsActive && identityUser.IsActive;
        StaffManagementRules.ValidatePasswordResetEligibility(
            GetActorRoles(),
            membership.PrimaryRole,
            identityUser.IsPlatformAdmin,
            isActive);

        var token = await _userManager.GeneratePasswordResetTokenAsync(identityUser);
        var result = await _userManager.ResetPasswordAsync(identityUser, token, request.NewPassword);
        if (!result.Succeeded)
        {
            var errText = string.Join(" ", result.Errors.Select(e => e.Description));
            AddAuditLog(tenantId, "Staff.PasswordResetFailed", userId, null,
                new Dictionary<string, object?> { ["Method"] = "AdminIdentityReset", ["Reason"] = errText });
            await _context.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException(errText);
        }

        await _userManager.UpdateSecurityStampAsync(identityUser);

        AddAuditLog(tenantId, "Staff.PasswordResetCompleted", userId, null,
            new Dictionary<string, object?> { ["Method"] = "AdminIdentityReset", ["SessionsRevoked"] = true });

        await _context.SaveChangesAsync(cancellationToken);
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
        EnsureCanManageStaff();

        var targetIdentity = await _userManager.FindByIdAsync(request.UserId.ToString());
        if (targetIdentity == null)
            throw new KeyNotFoundException($"Staff member with ID {request.UserId} not found.");
        EnsureGlobalIdentityOwnership(targetIdentity, tenantId);

        var branch = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == request.BranchId && b.TenantId == tenantId && !b.IsDeleted, cancellationToken);

        if (branch == null)
            throw new KeyNotFoundException($"Branch with ID {request.BranchId} not found in this organization.");

        var systemRole = StaffManagementRules.ParseValidRole(request.Role);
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

        AddAuditLog(tenantId, "Staff.ScopeGranted", request.UserId, null,
            new Dictionary<string, object?>
            {
                ["BranchId"] = branch.Id,
                ["BranchName"] = branch.Name,
                ["ScopeRole"] = systemRole.ToString(),
                ["Grade"] = normalizedGrade,
                ["Section"] = normalizedSection,
                ["Subject"] = normalizedSubject
            },
            schoolId: branch.SchoolId,
            branchId: branch.Id);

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
        EnsureCanManageStaff();

        var grant = await _context.UserScopeGrants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(g => g.Id == grantId && g.TenantId == tenantId && !g.IsDeleted, cancellationToken);

        if (grant == null) return false;

        grant.IsActive = false;
        grant.IsDeleted = true;

        AddAuditLog(tenantId, "Staff.ScopeRevoked", grant.UserId,
            new Dictionary<string, object?> { ["GrantId"] = grant.Id, ["ScopeRole"] = grant.Role.ToString(), ["BranchId"] = grant.BranchId },
            new Dictionary<string, object?> { ["IsActive"] = false },
            schoolId: grant.SchoolId,
            branchId: grant.BranchId);

        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }
}
