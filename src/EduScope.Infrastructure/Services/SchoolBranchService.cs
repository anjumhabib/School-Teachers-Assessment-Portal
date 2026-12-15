using System.Text.Json;
using EduScope.Application.Common.Exceptions;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Tenancy;
using EduScope.Domain.Entities.Audit;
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
    private readonly IAuditService _auditService;

    public SchoolBranchService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFeatureEntitlementService entitlementService,
        IAuditService auditService)
    {
        _context = context;
        _tenantContext = tenantContext;
        _entitlementService = entitlementService;
        _auditService = auditService;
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

        var prevMode = school.ApprovalMode;
        school.ApprovalMode = mode;
        RecordSchoolSettingsAudit(school, "SchoolSettings.ApprovalPolicyUpdated",
            new { ApprovalMode = prevMode.ToString() },
            new { ApprovalMode = mode.ToString(), EffectiveScope = "NewlySubmittedAssessments" });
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

        var prevMode = school.ObservationReleaseMode;
        school.ObservationReleaseMode = mode;
        RecordSchoolSettingsAudit(school, "SchoolSettings.ReleasePolicyUpdated",
            new { ObservationReleaseMode = prevMode.ToString() },
            new { ObservationReleaseMode = mode.ToString(), EffectiveScope = "FinalApprovalEvaluation" });
        await _context.SaveChangesAsync(cancellationToken);
        return MapSchoolToDto(school);
    }

    public async Task<SchoolSettingsDto?> GetSchoolSettingsAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: false, cancellationToken);
        if (school == null) return null;
        return MapSettingsToDto(school, CanEditSchoolSettings(school));
    }

    public async Task<SchoolSettingsDto?> UpdateSchoolProfileAsync(Guid id, UpdateSchoolProfileRequest request, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: true, cancellationToken);
        if (school == null) return null;

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new InvalidOperationException("School display name is required.");

        var trimmedName = request.Name.Trim();
        if (trimmedName.Length > 200)
            throw new InvalidOperationException("School display name cannot exceed 200 characters.");

        var tzId = SchoolSettingsPolicyHelper.ValidateTimeZone(request.TimeZoneId);

        var oldValues = new
        {
            school.Name,
            school.ContactEmail,
            school.ContactPhone,
            school.Address,
            school.TimeZoneId
        };

        school.Name = trimmedName;
        school.ContactEmail = string.IsNullOrWhiteSpace(request.ContactEmail) ? null : request.ContactEmail.Trim();
        school.ContactPhone = string.IsNullOrWhiteSpace(request.ContactPhone) ? null : request.ContactPhone.Trim();
        school.Address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        school.TimeZoneId = tzId;

        RecordSchoolSettingsAudit(school, "SchoolSettings.ProfileUpdated", oldValues, new
        {
            school.Name,
            school.ContactEmail,
            school.ContactPhone,
            school.Address,
            school.TimeZoneId
        });

        await _context.SaveChangesAsync(cancellationToken);
        return MapSettingsToDto(school, true);
    }

    public async Task<SchoolSettingsDto?> UpdateSchoolLogoAsync(Guid id, Guid fileId, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: true, cancellationToken);
        if (school == null) return null;

        var linked = await EvidenceLinkingHelper.ValidateAndLinkAsync(
            _context,
            school.TenantId,
            school.Id,
            null,
            _tenantContext.UserId ?? Guid.Empty,
            "SchoolLogo",
            school.Id,
            [fileId],
            school.LogoFileId.HasValue ? new HashSet<Guid> { school.LogoFileId.Value } : null,
            cancellationToken);

        if (!linked.TryGetValue(fileId, out var file))
            throw new InvalidOperationException("Uploaded logo file was not found.");

        var ext = Path.GetExtension(file.OriginalFileName);
        if (!string.Equals(ext, ".png", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ext, ".jpg", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(ext, ".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("School logo must be a PNG or JPG image.");
        }

        var oldLogoFileId = school.LogoFileId;
        school.LogoFileId = file.Id;
        school.LogoUrl = $"/api/v1/schools/{school.Id}/logo";

        RecordSchoolSettingsAudit(school, "SchoolSettings.LogoUpdated",
            new { LogoFileId = oldLogoFileId },
            new { LogoFileId = file.Id, file.OriginalFileName });

        await _context.SaveChangesAsync(cancellationToken);
        return MapSettingsToDto(school, true);
    }

    public async Task<SchoolSettingsDto?> RemoveSchoolLogoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: true, cancellationToken);
        if (school == null) return null;

        var oldLogoFileId = school.LogoFileId;
        var oldLogoUrl = school.LogoUrl;
        school.LogoFileId = null;
        school.LogoUrl = null;

        RecordSchoolSettingsAudit(school, "SchoolSettings.LogoRemoved",
            new { LogoFileId = oldLogoFileId, LogoUrl = oldLogoUrl },
            new { LogoFileId = (Guid?)null, LogoUrl = (string?)null });

        await _context.SaveChangesAsync(cancellationToken);
        return MapSettingsToDto(school, true);
    }

    public async Task<SchoolSettingsDto?> UpdateSchoolDeadlinesPolicyAsync(Guid id, UpdateSchoolDeadlinesPolicyRequest request, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: true, cancellationToken);
        if (school == null) return null;

        if (request.DefaultDueDaysOffset < 1 || request.DefaultDueDaysOffset > 30)
            throw new InvalidOperationException("Default due days offset must be between 1 and 30 working days.");

        var workingDaysCsv = SchoolSettingsPolicyHelper.NormalizeWorkingDays(request.WorkingDays);
        var holidaysJson = SchoolSettingsPolicyHelper.NormalizeHolidaysJson(request.Holidays);

        var oldValues = new
        {
            school.DefaultDueDaysOffset,
            school.WorkingDays,
            school.HolidaysJson
        };

        school.DefaultDueDaysOffset = request.DefaultDueDaysOffset;
        school.WorkingDays = workingDaysCsv;
        school.HolidaysJson = holidaysJson;

        RecordSchoolSettingsAudit(school, "SchoolSettings.DeadlinesUpdated", oldValues, new
        {
            school.DefaultDueDaysOffset,
            school.WorkingDays,
            school.HolidaysJson,
            EffectiveScope = "NewAssignmentsAndFutureOccurrences"
        });

        await _context.SaveChangesAsync(cancellationToken);
        return MapSettingsToDto(school, true);
    }

    public async Task<SchoolSettingsDto?> UpdateSchoolNotificationPolicyAsync(Guid id, UpdateSchoolNotificationPolicyRequest request, CancellationToken cancellationToken = default)
    {
        var school = await LoadAuthorizedSchoolAsync(id, requireEdit: true, cancellationToken);
        if (school == null) return null;

        if (request.ReminderLeadDays < 1 || request.ReminderLeadDays > 7)
            throw new InvalidOperationException("Upcoming reminder lead days must be between 1 and 7 days.");

        if (request.OverdueEscalationDays < 1 || request.OverdueEscalationDays > 30)
            throw new InvalidOperationException("Overdue escalation threshold must be between 1 and 30 days.");

        var escalationRole = SchoolSettingsPolicyHelper.ValidateEscalationRole(request.EscalationRecipientRole);

        var oldValues = new
        {
            school.EnableDueTomorrowReminders,
            school.EnableOverdueReminders,
            school.EnableAcknowledgementReminders,
            school.EnableCorrectiveActionReminders,
            school.ReminderLeadDays,
            school.OverdueEscalationDays,
            school.EscalationRecipientRole
        };

        school.EnableDueTomorrowReminders = request.EnableDueTomorrowReminders;
        school.EnableOverdueReminders = request.EnableOverdueReminders;
        school.EnableAcknowledgementReminders = request.EnableAcknowledgementReminders;
        school.EnableCorrectiveActionReminders = request.EnableCorrectiveActionReminders;
        school.ReminderLeadDays = request.ReminderLeadDays;
        school.OverdueEscalationDays = request.OverdueEscalationDays;
        school.EscalationRecipientRole = escalationRole;

        RecordSchoolSettingsAudit(school, "SchoolSettings.NotificationsUpdated", oldValues, new
        {
            school.EnableDueTomorrowReminders,
            school.EnableOverdueReminders,
            school.EnableAcknowledgementReminders,
            school.EnableCorrectiveActionReminders,
            school.ReminderLeadDays,
            school.OverdueEscalationDays,
            school.EscalationRecipientRole
        });

        await _context.SaveChangesAsync(cancellationToken);
        return MapSettingsToDto(school, true);
    }

    private async Task<School?> LoadAuthorizedSchoolAsync(Guid id, bool requireEdit, CancellationToken ct)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, ct);

        if (school == null) return null;

        if (_tenantContext.TenantId == Guid.Empty || school.TenantId != _tenantContext.TenantId)
            return null;

        if (!CanReadSchoolSettings(school))
            throw new UnauthorizedAccessException("You are not authorized to view settings for this school.");

        if (requireEdit && !CanEditSchoolSettings(school))
            throw new UnauthorizedAccessException("You do not have permission to modify settings for this school.");

        return school;
    }

    private bool CanReadSchoolSettings(School school)
    {
        if (_tenantContext.IsPlatformAdmin)
            return _tenantContext.TenantId == school.TenantId;

        if (_tenantContext.HasRole(SystemRole.Owner))
            return !_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == school.Id;

        if (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.SchoolAdmin))
            return _tenantContext.SchoolId.HasValue && _tenantContext.SchoolId.Value == school.Id;

        return false;
    }

    private bool CanEditSchoolSettings(School school)
    {
        if (_tenantContext.IsPlatformAdmin)
            return _tenantContext.TenantId == school.TenantId;

        if (_tenantContext.HasRole(SystemRole.Owner))
            return !_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == school.Id;

        if (_tenantContext.HasRole(SystemRole.Principal))
            return _tenantContext.SchoolId.HasValue && _tenantContext.SchoolId.Value == school.Id;

        return false;
    }

    private void RecordSchoolSettingsAudit(School school, string action, object oldValues, object newValues)
    {
        var summary = action switch
        {
            "SchoolSettings.ApprovalPolicyUpdated" => $"Updated assessment approval rules for {school.Name} from {(school.ApprovalMode == ApprovalMode.TwoTier ? "One Approval" : "Two Approvals")} to {(school.ApprovalMode == ApprovalMode.TwoTier ? "Two Approvals" : "One Approval")}.",
            "SchoolSettings.ReleasePolicyUpdated" => $"Updated observation release policy for {school.Name} to {(school.ObservationReleaseMode == ObservationReleaseMode.ManualRelease ? "Manual Release" : "Automatic on Approval")}.",
            "SchoolSettings.ProfileUpdated" => $"Updated school profile and branding settings for {school.Name}.",
            "SchoolSettings.LogoUpdated" => $"Updated school logo for {school.Name}.",
            "SchoolSettings.LogoRemoved" => $"Removed school logo for {school.Name}.",
            "SchoolSettings.DeadlinesUpdated" => $"Updated working days, holidays, and default due-day deadlines for {school.Name}.",
            "SchoolSettings.NotificationsPolicyUpdated" => $"Updated notification and escalation policy for {school.Name}.",
            _ => $"Updated school settings ({action}) for {school.Name}."
        };

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = school.TenantId,
            SchoolId = school.Id,
            Action = action,
            Category = "Settings",
            EntityType = nameof(School),
            EntityId = school.Id.ToString(),
            Outcome = "Succeeded",
            Summary = summary,
            OldValues = oldValues,
            NewValues = newValues
        });
    }

    private static SchoolSettingsDto MapSettingsToDto(School s, bool canEdit)
    {
        var workingDays = s.WorkingDays
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        var holidays = SchoolSettingsPolicyHelper.ParseHolidays(s.HolidaysJson)
            .OrderBy(d => d)
            .Select(d => d.ToString("yyyy-MM-dd"))
            .ToList();

        return new SchoolSettingsDto(
            SchoolId: s.Id,
            TenantId: s.TenantId,
            Name: s.Name,
            Code: s.Code,
            ContactEmail: s.ContactEmail,
            ContactPhone: s.ContactPhone,
            Address: s.Address,
            TimeZoneId: string.IsNullOrWhiteSpace(s.TimeZoneId) ? SchoolDateTimeHelper.DefaultTimeZoneId : s.TimeZoneId,
            LogoUrl: s.LogoUrl,
            LogoFileId: s.LogoFileId,
            ApprovalMode: s.ApprovalMode.ToString(),
            ObservationReleaseMode: s.ObservationReleaseMode.ToString(),
            DefaultDueDaysOffset: s.DefaultDueDaysOffset > 0 ? s.DefaultDueDaysOffset : 2,
            WorkingDays: workingDays.Count > 0 ? workingDays : ["Mon", "Tue", "Wed", "Thu", "Fri"],
            Holidays: holidays,
            EnableDueTomorrowReminders: s.EnableDueTomorrowReminders,
            EnableOverdueReminders: s.EnableOverdueReminders,
            EnableAcknowledgementReminders: s.EnableAcknowledgementReminders,
            EnableCorrectiveActionReminders: s.EnableCorrectiveActionReminders,
            ReminderLeadDays: s.ReminderLeadDays > 0 ? s.ReminderLeadDays : 1,
            OverdueEscalationDays: s.OverdueEscalationDays > 0 ? s.OverdueEscalationDays : 3,
            EscalationRecipientRole: string.IsNullOrWhiteSpace(s.EscalationRecipientRole) ? "Principal" : s.EscalationRecipientRole,
            CanEdit: canEdit);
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
