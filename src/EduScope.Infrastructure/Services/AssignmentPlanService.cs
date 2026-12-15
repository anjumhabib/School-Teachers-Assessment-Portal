using System.Text.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class AssignmentPlanService : IAssignmentPlanService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly ITaskRecurrenceService _recurrenceService;
    private readonly ICoordinatorScopeService _coordinatorScopeService;
    private readonly IFeatureEntitlementService _entitlementService;
    private readonly IStudentEnrollmentService _studentEnrollmentService;
    private readonly ILogger<AssignmentPlanService> _logger;
    private readonly INotificationDispatcher? _notificationDispatcher;
    private readonly IAuditService? _auditService;

    public AssignmentPlanService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        ITaskRecurrenceService recurrenceService,
        ICoordinatorScopeService coordinatorScopeService,
        IFeatureEntitlementService entitlementService,
        IStudentEnrollmentService studentEnrollmentService,
        ILogger<AssignmentPlanService> logger,
        INotificationDispatcher? notificationDispatcher = null,
        IAuditService? auditService = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _recurrenceService = recurrenceService;
        _coordinatorScopeService = coordinatorScopeService;
        _entitlementService = entitlementService;
        _studentEnrollmentService = studentEnrollmentService;
        _logger = logger;
        _notificationDispatcher = notificationDispatcher;
        _auditService = auditService;
    }

    public async Task<AssignmentPlanDto> CreateAssignmentPlanAsync(
        CreateAssignmentPlanRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var tenantId = _tenantContext.TenantId != Guid.Empty
            ? _tenantContext.TenantId
            : throw new InvalidOperationException("Active tenant context is required.");
        var schoolId = request.SchoolId ?? _tenantContext.SchoolId ?? throw new InvalidOperationException("School ID is required.");
        var branchId = request.BranchId ?? _tenantContext.ActiveBranchId ?? throw new InvalidOperationException("Branch ID is required.");

        // Validate scheduling date with school time zone
        var branch = await _context.Branches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == branchId, ct);
        var localToday = SchoolDateTimeHelper.GetLocalToday(branch?.TimeZoneId);

        if (request.StartDate.Date < localToday)
        {
            throw new InvalidOperationException("The scheduled date cannot be in the past. Please select today or a future date.");
        }

        if (request.EndDate.HasValue && request.EndDate.Value.Date < request.StartDate.Date)
        {
            throw new InvalidOperationException("The recurrence end date cannot be earlier than the start date.");
        }

        // Resolve & validate Academic Session before creating the plan
        var resolvedSessionId = await ResolveAndValidateAcademicSessionAsync(
            tenantId,
            schoolId,
            branchId,
            request.AcademicSessionId,
            ct);

        // 1. Validate Template
        var template = await _context.AssessmentTemplates
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.TenantId == tenantId && !t.IsDeleted, ct);

        if (template == null)
            throw new KeyNotFoundException($"Assessment template '{request.TemplateId}' was not found.");

        if (!template.IsActive)
            throw new InvalidOperationException($"Template '{template.Name}' ({template.Code}) is inactive or archived and cannot be assigned.");

        var publishedVersion = template.Versions
            .FirstOrDefault(v => v.Id == template.CurrentPublishedVersionId && v.Status == TemplateStatus.Published)
            ?? template.Versions.Where(v => v.Status == TemplateStatus.Published).OrderByDescending(v => v.VersionNumber).FirstOrDefault();

        if (publishedVersion == null)
            throw new InvalidOperationException($"Template '{template.Name}' has no published version. Only published templates can be assigned.");

        // 2. Resolve Academic Context
        string gradeName = string.Empty;
        if (request.GradeClassId.HasValue)
        {
            var grade = await _context.GradeClasses.FirstOrDefaultAsync(g => g.Id == request.GradeClassId.Value, ct);
            if (grade != null) gradeName = grade.Name;
        }

        string sectionName = string.Empty;
        if (request.ClassSectionId.HasValue)
        {
            var sec = await _context.ClassSections.Include(s => s.GradeClass).FirstOrDefaultAsync(s => s.Id == request.ClassSectionId.Value, ct);
            if (sec != null)
            {
                sectionName = sec.SectionName;
                if (string.IsNullOrEmpty(gradeName) && sec.GradeClass != null)
                    gradeName = sec.GradeClass.Name;
            }
        }

        string subjectName = string.Empty;
        if (request.SubjectId.HasValue)
        {
            var sub = await _context.SubjectMasters.FirstOrDefaultAsync(s => s.Id == request.SubjectId.Value, ct);
            if (sub != null) subjectName = sub.Name;
        }

        string targetTeacherName = string.Empty;
        if (request.TargetTeacherUserId.HasValue)
        {
            var teacher = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == request.TargetTeacherUserId.Value, ct);
            if (teacher != null) targetTeacherName = teacher.FullName;
        }

        var assignee = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == request.AssigneeUserId, ct);
        if (assignee == null)
            throw new KeyNotFoundException($"Assigned coordinator user '{request.AssigneeUserId}' was not found.");

        // 3. Coordinator Scope Validation
        // Coordinators must have an authorized scope covering this branch, grade, section, or subject
        bool isAuthorized = await _coordinatorScopeService.CanEvaluateOccurrenceAsync(
            request.AssigneeUserId,
            branchId,
            gradeName,
            sectionName,
            subjectName,
            ct);

        if (!isAuthorized)
        {
            _logger.LogWarning("Coordinator '{AssigneeName}' ({AssigneeId}) is not authorized for scope '{GradeName} {SectionName} - {SubjectName}' at branch {BranchId}",
                assignee.FullName, request.AssigneeUserId, gradeName, sectionName, subjectName, branchId);
            throw new InvalidOperationException($"Coordinator '{assignee.FullName}' is not authorized to evaluate {gradeName} {sectionName} {subjectName} at the selected campus.");
        }

        // 4. Quota Check
        await _entitlementService.EnsureWithinQuotaAsync(tenantId, LimitKey.MaxAssessmentsPerMonth, 1, ct);

        // 5. Parse Enums & Recurrence
        if (!Enum.TryParse<AssessmentTargetType>(request.TargetType, true, out var targetType))
            targetType = AssessmentTargetType.Teacher;

        if (!Enum.TryParse<RecurrenceFrequency>(request.Frequency, true, out var frequency))
            frequency = RecurrenceFrequency.Weekly;

        string scopeDesc = !string.IsNullOrEmpty(gradeName) || !string.IsNullOrEmpty(subjectName)
            ? $"{gradeName}{(string.IsNullOrEmpty(sectionName) ? "" : $"-{sectionName}")}{(string.IsNullOrEmpty(subjectName) ? "" : $" · {subjectName}")}".Trim()
            : template.Category;

        var schoolPolicy = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Id == schoolId && !s.IsDeleted)
            .Select(s => new { s.DefaultDueDaysOffset, s.WorkingDays, s.HolidaysJson })
            .FirstOrDefaultAsync(ct);

        int resolvedDueDaysOffset = request.DueDaysOffset > 0
            ? request.DueDaysOffset
            : (schoolPolicy?.DefaultDueDaysOffset > 0 ? schoolPolicy.DefaultDueDaysOffset : 2);

        var plan = new AssignmentPlan
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            Title = string.IsNullOrWhiteSpace(request.Title) ? $"{template.Name} ({scopeDesc})" : request.Title.Trim(),
            Instructions = request.Instructions,
            TemplateId = template.Id,
            AssigneeUserId = request.AssigneeUserId,
            SupervisorUserId = request.SupervisorUserId,
            TargetType = targetType,
            AcademicSessionId = resolvedSessionId,
            GradeClassId = request.GradeClassId,
            ClassSectionId = request.ClassSectionId,
            SubjectId = request.SubjectId,
            TargetTeacherUserId = request.TargetTeacherUserId,
            ScopeDescription = scopeDesc,
            ExecutionMode = request.ExecutionMode,
            Priority = request.Priority,
            Frequency = frequency,
            StartDate = request.StartDate.Date,
            EndDate = request.EndDate?.Date,
            DueDaysOffset = resolvedDueDaysOffset,
            IsActive = true,
            Status = "Active",
            RecurrenceRuleJson = request.RecurrenceRuleJson
        };

        // Compute first next occurrence date
        plan.NextOccurrenceDate = plan.StartDate;

        _context.AssignmentPlans.Add(plan);
        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            Action = "AssignmentPlan.Created",
            Category = "Assignment",
            EntityType = nameof(AssignmentPlan),
            EntityId = plan.Id.ToString(),
            Summary = $"Created assignment plan '{plan.Title}' assigned to {assignee.FullName}.",
            NewValues = new { plan.Title, Assignee = assignee.FullName, Frequency = frequency.ToString(), plan.StartDate }
        });
        await _context.SaveChangesAsync(ct);

        // 6. Optionally Generate Immediate Occurrence
        if (request.GenerateImmediateOccurrence)
        {
            var occ = await GenerateOccurrenceForPlanAsync(plan, publishedVersion, plan.StartDate, assignee.FullName, gradeName, sectionName, subjectName, targetTeacherName, ct);
            if (occ != null && !plan.Occurrences.Any(o => o.Id == occ.Id))
            {
                plan.Occurrences.Add(occ);
            }
            plan.LastOccurrenceDate = plan.StartDate;
            if (frequency == RecurrenceFrequency.OneTime)
            {
                plan.NextOccurrenceDate = null;
            }
            else
            {
                var cal = await GetSchoolCalendarAsync(schoolId, ct);
                plan.NextOccurrenceDate = _recurrenceService.CalculateNextOccurrenceDate(
                    plan.StartDate, frequency, plan.RecurrenceRuleJson, cal.Holidays, cal.WorkingDays);
            }
            await _context.SaveChangesAsync(ct);
        }

        return await MapToDtoAsync(plan, ct);
    }

    /// <summary>
    /// Validates an explicitly supplied academic session against tenant/school/branch and open status,
    /// or resolves the single active current academic session configured for the campus.
    /// </summary>
    private async Task<Guid> ResolveAndValidateAcademicSessionAsync(
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        Guid? requestedSessionId,
        CancellationToken ct)
    {
        if (requestedSessionId.HasValue)
        {
            var explicitSession = await _context.AcademicSessions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == requestedSessionId.Value && !s.IsDeleted, ct);

            if (explicitSession == null)
                throw new KeyNotFoundException($"Academic session '{requestedSessionId.Value}' was not found.");

            if (explicitSession.TenantId != tenantId ||
                explicitSession.SchoolId != schoolId ||
                explicitSession.BranchId != branchId)
            {
                throw new UnauthorizedAccessException(
                    "The selected academic session does not belong to the authorized tenant, school, or campus.");
            }

            if (explicitSession.IsClosed)
            {
                throw new InvalidOperationException(
                    $"Academic session '{explicitSession.Name}' is closed and cannot be used for new assignments.");
            }

            return explicitSession.Id;
        }

        var currentSessions = await _context.AcademicSessions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.TenantId == tenantId &&
                        s.SchoolId == schoolId &&
                        s.BranchId == branchId &&
                        s.IsCurrent &&
                        !s.IsDeleted)
            .ToListAsync(ct);

        if (currentSessions.Count == 0)
        {
            throw new InvalidOperationException(
                "No active current academic session is configured for this campus. Please configure a current academic session in Academic Setup before creating an assessment assignment.");
        }

        if (currentSessions.Count > 1)
        {
            throw new InvalidOperationException(
                "Multiple current academic sessions are configured for this campus. Please resolve the duplicate current session in Academic Setup before creating an assessment assignment.");
        }

        if (currentSessions[0].IsClosed)
        {
            throw new InvalidOperationException(
                $"The current academic session '{currentSessions[0].Name}' is closed. Please configure an open current academic session in Academic Setup.");
        }

        return currentSessions[0].Id;
    }

    public async Task<List<AssignmentPlanDto>> GetAssignmentPlansAsync(
        AssignmentPlanFilter filter,
        CancellationToken ct = default)
    {
        var query = _context.AssignmentPlans
            .Include(p => p.Template)
            .Include(p => p.Occurrences)
            .AsQueryable();

        if (filter.BranchId.HasValue)
            query = query.Where(p => p.BranchId == filter.BranchId.Value);

        if (filter.AcademicSessionId.HasValue)
            query = query.Where(p => p.AcademicSessionId == filter.AcademicSessionId.Value);

        if (filter.TemplateId.HasValue)
            query = query.Where(p => p.TemplateId == filter.TemplateId.Value);

        if (filter.AssigneeUserId.HasValue)
            query = query.Where(p => p.AssigneeUserId == filter.AssigneeUserId.Value);

        if (!string.IsNullOrEmpty(filter.Status))
            query = query.Where(p => p.Status == filter.Status);

        if (!string.IsNullOrEmpty(filter.TargetType) && Enum.TryParse<AssessmentTargetType>(filter.TargetType, true, out var targetType))
            query = query.Where(p => p.TargetType == targetType);

        var list = await query.OrderByDescending(p => p.CreatedAtUtc).ToListAsync(ct);

        var dtoList = new List<AssignmentPlanDto>();
        foreach (var plan in list)
        {
            dtoList.Add(await MapToDtoAsync(plan, ct));
        }

        return dtoList;
    }

    public async Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(
        Guid id,
        CancellationToken ct = default)
    {
        var plan = await _context.AssignmentPlans
            .Include(p => p.Template)
            .Include(p => p.Occurrences)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (plan == null) return null;

        return await MapToDtoAsync(plan, ct);
    }

    public async Task<AssignmentPlanDto> UpdateAssignmentPlanAsync(
        Guid id,
        UpdateAssignmentPlanRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var plan = await _context.AssignmentPlans
            .Include(p => p.Template)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (plan == null)
            throw new KeyNotFoundException($"Assignment plan '{id}' was not found.");

        plan.Title = string.IsNullOrWhiteSpace(request.Title) ? plan.Title : request.Title.Trim();
        plan.Instructions = request.Instructions;
        plan.SupervisorUserId = request.SupervisorUserId;
        plan.Priority = request.Priority;
        plan.DueDaysOffset = request.DueDaysOffset > 0 ? request.DueDaysOffset : 2;
        plan.EndDate = request.EndDate?.Date;
        plan.IsActive = request.IsActive;
        plan.Status = request.IsActive ? "Active" : "Paused";
        plan.RecurrenceRuleJson = request.RecurrenceRuleJson;

        if (Enum.TryParse<RecurrenceFrequency>(request.Frequency, true, out var freq))
        {
            plan.Frequency = freq;
        }

        // Recalculate next occurrence date
        var baseDate = plan.LastOccurrenceDate ?? plan.StartDate;
        var cal = await GetSchoolCalendarAsync(plan.SchoolId, ct);
        plan.NextOccurrenceDate = plan.Frequency == RecurrenceFrequency.OneTime
            ? null
            : _recurrenceService.CalculateNextOccurrenceDate(baseDate, plan.Frequency, plan.RecurrenceRuleJson, cal.Holidays, cal.WorkingDays);

        await _context.SaveChangesAsync(ct);

        return await MapToDtoAsync(plan, ct);
    }

    public async Task<AssignmentPlanDto> PauseAssignmentPlanAsync(
        Guid id,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var plan = await _context.AssignmentPlans.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (plan == null) throw new KeyNotFoundException($"Assignment plan '{id}' was not found.");

        var prevStatus = plan.Status;
        plan.IsActive = false;
        plan.Status = "Paused";
        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            Action = "AssignmentPlan.Paused",
            Category = "Assignment",
            EntityType = nameof(AssignmentPlan),
            EntityId = plan.Id.ToString(),
            Summary = $"Paused assignment plan '{plan.Title}'.",
            OldValues = new { Status = prevStatus, IsActive = true },
            NewValues = new { Status = "Paused", IsActive = false }
        });
        await _context.SaveChangesAsync(ct);

        return await MapToDtoAsync(plan, ct);
    }

    public async Task<AssignmentPlanDto> ResumeAssignmentPlanAsync(
        Guid id,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var plan = await _context.AssignmentPlans.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (plan == null) throw new KeyNotFoundException($"Assignment plan '{id}' was not found.");

        var prevStatus = plan.Status;
        plan.IsActive = true;
        plan.Status = "Active";

        var cal = await GetSchoolCalendarAsync(plan.SchoolId, ct);
        var baseDate = SchoolDateTimeHelper.GetLocalToday(cal.TimeZoneId);
        plan.NextOccurrenceDate = plan.Frequency == RecurrenceFrequency.OneTime
            ? null
            : _recurrenceService.CalculateNextOccurrenceDate(baseDate, plan.Frequency, plan.RecurrenceRuleJson, cal.Holidays, cal.WorkingDays);

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            Action = "AssignmentPlan.Resumed",
            Category = "Assignment",
            EntityType = nameof(AssignmentPlan),
            EntityId = plan.Id.ToString(),
            Summary = $"Resumed assignment plan '{plan.Title}'.",
            OldValues = new { Status = prevStatus, IsActive = false },
            NewValues = new { Status = "Active", IsActive = true }
        });

        await _context.SaveChangesAsync(ct);

        return await MapToDtoAsync(plan, ct);
    }

    public async Task<AssignmentPlanDto> ReassignCoordinatorAsync(
        Guid id,
        ReassignCoordinatorRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var plan = await _context.AssignmentPlans
            .Include(p => p.Occurrences)
            .FirstOrDefaultAsync(p => p.Id == id, ct);

        if (plan == null) throw new KeyNotFoundException($"Assignment plan '{id}' was not found.");

        var newAssignee = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == request.NewAssigneeUserId, ct);
        if (newAssignee == null) throw new KeyNotFoundException($"New coordinator '{request.NewAssigneeUserId}' was not found.");

        // Check new coordinator scope
        string gradeName = string.Empty;
        string sectionName = string.Empty;
        string subjectName = string.Empty;

        if (plan.GradeClassId.HasValue)
        {
            var g = await _context.GradeClasses.FirstOrDefaultAsync(x => x.Id == plan.GradeClassId.Value, ct);
            if (g != null) gradeName = g.Name;
        }
        if (plan.ClassSectionId.HasValue)
        {
            var s = await _context.ClassSections.FirstOrDefaultAsync(x => x.Id == plan.ClassSectionId.Value, ct);
            if (s != null) sectionName = s.SectionName;
        }
        if (plan.SubjectId.HasValue)
        {
            var sub = await _context.SubjectMasters.FirstOrDefaultAsync(x => x.Id == plan.SubjectId.Value, ct);
            if (sub != null) subjectName = sub.Name;
        }

        bool isAuth = await _coordinatorScopeService.CanEvaluateOccurrenceAsync(
            request.NewAssigneeUserId,
            plan.BranchId,
            gradeName,
            sectionName,
            subjectName,
            ct);

        if (!isAuth)
        {
            throw new InvalidOperationException($"New coordinator '{newAssignee.FullName}' is not authorized for the scope of this assignment.");
        }

        var previousAssigneeId = plan.AssigneeUserId;
        plan.AssigneeUserId = request.NewAssigneeUserId;

        var scheduledOccurrences = new List<TaskOccurrence>();
        // If requested, update future/scheduled occurrences while strictly preserving completed/submitted occurrences!
        if (request.UpdateScheduledOccurrences)
        {
            scheduledOccurrences = plan.Occurrences
                .Where(o => o.Status == TaskOccurrenceStatus.Scheduled)
                .ToList();

            foreach (var occ in scheduledOccurrences)
            {
                occ.AssigneeUserId = request.NewAssigneeUserId;
                occ.AssigneeName = newAssignee.FullName;

                // Also update instances linked to this occurrence if in Draft
                var instances = await _context.AssessmentInstances
                    .Where(a => a.TaskOccurrenceId == occ.Id && a.Status == AssessmentStatus.Draft)
                    .ToListAsync(ct);

                foreach (var inst in instances)
                {
                    inst.EvaluatorUserId = request.NewAssigneeUserId;
                }
            }
        }

        if (_notificationDispatcher != null && previousAssigneeId != request.NewAssigneeUserId)
        {
            var singleOcc = scheduledOccurrences.Count == 1 ? scheduledOccurrences[0] : null;
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = plan.TenantId,
                SchoolId = plan.SchoolId,
                BranchId = plan.BranchId,
                RecipientUserIds = new[] { request.NewAssigneeUserId },
                Type = NotificationType.AssignmentReassigned,
                Title = "Assessment task reassigned",
                Message = $"{plan.Title} has been assigned to you.",
                RelatedEntityType = singleOcc != null ? "TaskOccurrence" : "AssignmentPlan",
                RelatedEntityId = singleOcc != null ? singleOcc.Id : plan.Id,
                DestinationUrl = singleOcc != null ? $"/tasks/{singleOcc.Id}" : "/tasks",
                EventKeyPrefix = $"plan-reassigned:{plan.Id:N}:{request.NewAssigneeUserId:N}:{Guid.NewGuid():N}"
            }, ct);
        }

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            Action = "AssignmentPlan.Reassigned",
            Category = "Assignment",
            EntityType = nameof(AssignmentPlan),
            EntityId = plan.Id.ToString(),
            Summary = $"Reassigned '{plan.Title}' to {newAssignee.FullName}.",
            OldValues = new { AssigneeUserId = previousAssigneeId },
            NewValues = new { AssigneeUserId = request.NewAssigneeUserId, AssigneeName = newAssignee.FullName, UpdatedScheduledCount = scheduledOccurrences.Count }
        });

        await _context.SaveChangesAsync(ct);
        return await MapToDtoAsync(plan, ct);
    }

    public async Task<AssignmentPlanDto> CloseAssignmentPlanAsync(
        Guid id,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var plan = await _context.AssignmentPlans.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (plan == null) throw new KeyNotFoundException($"Assignment plan '{id}' was not found.");

        plan.IsActive = false;
        plan.Status = "Completed";
        plan.NextOccurrenceDate = null;

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            Action = "AssignmentPlan.Closed",
            Category = "Assignment",
            EntityType = nameof(AssignmentPlan),
            EntityId = plan.Id.ToString(),
            Summary = $"Closed assignment plan '{plan.Title}'.",
            NewValues = new { Status = "Completed", IsActive = false }
        });

        await _context.SaveChangesAsync(ct);
        return await MapToDtoAsync(plan, ct);
    }

    public async Task<GenerateDueOccurrencesResult> GenerateDueOccurrencesAsync(
        GenerateDueOccurrencesRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        EnsureCanManageAssignments();
        var cutoff = (request.UpToDate ?? DateTime.UtcNow).Date;
        var query = _context.AssignmentPlans
            .Include(p => p.Template)
                .ThenInclude(t => t!.Versions)
            .Where(p => p.IsActive && p.Status == "Active");

        if (request.BranchId.HasValue)
            query = query.Where(p => p.BranchId == request.BranchId.Value);

        if (request.AssignmentPlanId.HasValue)
            query = query.Where(p => p.Id == request.AssignmentPlanId.Value);

        var activePlans = await query.ToListAsync(ct);

        int generated = 0;
        int skipped = 0;
        int oneTimeAlreadyGenerated = 0;
        var titles = new List<string>();

        foreach (var plan in activePlans)
        {
            if (plan.Frequency == RecurrenceFrequency.OneTime && !plan.NextOccurrenceDate.HasValue)
            {
                var hasExistingOccurrence = await _context.TaskOccurrences.AnyAsync(t => t.AssignmentPlanId == plan.Id, ct);
                if (hasExistingOccurrence || plan.LastOccurrenceDate.HasValue)
                {
                    oneTimeAlreadyGenerated++;
                    continue;
                }
            }

            while (plan.NextOccurrenceDate.HasValue && plan.NextOccurrenceDate.Value.Date <= cutoff)
            {
                // Check if end date passed
                if (plan.EndDate.HasValue && plan.NextOccurrenceDate.Value.Date > plan.EndDate.Value.Date)
                {
                    plan.IsActive = false;
                    plan.Status = "Completed";
                    break;
                }

                var template = plan.Template;
                var publishedVersion = template?.Versions
                    .FirstOrDefault(v => v.Id == template.CurrentPublishedVersionId && v.Status == TemplateStatus.Published)
                    ?? template?.Versions.Where(v => v.Status == TemplateStatus.Published).OrderByDescending(v => v.VersionNumber).FirstOrDefault();

                if (publishedVersion == null) break;

                var assignee = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == plan.AssigneeUserId, ct);
                string assigneeName = assignee?.FullName ?? "Assigned Coordinator";

                string gradeName = string.Empty;
                string sectionName = string.Empty;
                string subjectName = string.Empty;
                string teacherName = string.Empty;

                if (plan.GradeClassId.HasValue)
                {
                    var g = await _context.GradeClasses.FirstOrDefaultAsync(x => x.Id == plan.GradeClassId.Value, ct);
                    if (g != null) gradeName = g.Name;
                }
                if (plan.ClassSectionId.HasValue)
                {
                    var s = await _context.ClassSections.FirstOrDefaultAsync(x => x.Id == plan.ClassSectionId.Value, ct);
                    if (s != null) sectionName = s.SectionName;
                }
                if (plan.SubjectId.HasValue)
                {
                    var sub = await _context.SubjectMasters.FirstOrDefaultAsync(x => x.Id == plan.SubjectId.Value, ct);
                    if (sub != null) subjectName = sub.Name;
                }
                if (plan.TargetTeacherUserId.HasValue)
                {
                    var t = await _context.DomainUsers.FirstOrDefaultAsync(x => x.Id == plan.TargetTeacherUserId.Value, ct);
                    if (t != null) teacherName = t.FullName;
                }

                var occDate = plan.NextOccurrenceDate.Value.Date;
                var occ = await GenerateOccurrenceForPlanAsync(
                    plan,
                    publishedVersion,
                    occDate,
                    assigneeName,
                    gradeName,
                    sectionName,
                    subjectName,
                    teacherName,
                    ct);

                if (occ != null)
                {
                    generated++;
                    titles.Add($"{occ.Title} ({occ.ScheduledDate:yyyy-MM-dd})");
                }
                else
                {
                    skipped++;
                }

                plan.LastOccurrenceDate = occDate;
                DateTime? nextDate;
                if (plan.Frequency == RecurrenceFrequency.OneTime)
                {
                    nextDate = null;
                }
                else
                {
                    var cal = await GetSchoolCalendarAsync(plan.SchoolId, ct);
                    nextDate = _recurrenceService.CalculateNextOccurrenceDate(
                        occDate, plan.Frequency, plan.RecurrenceRuleJson, cal.Holidays, cal.WorkingDays);
                }

                if (nextDate.HasValue && nextDate.Value.Date <= occDate)
                {
                    break; // Prevent infinite loop if recurrence doesn't advance
                }

                plan.NextOccurrenceDate = nextDate;
            }
        }

        if (generated > 0 && activePlans.Count > 0)
        {
            var firstPlan = activePlans[0];
            _auditService?.Stage(new AuditEntryRequest
            {
                TenantId = firstPlan.TenantId,
                SchoolId = firstPlan.SchoolId,
                BranchId = firstPlan.BranchId,
                Action = "TaskOccurrence.Generated",
                Category = "Assignment",
                EntityType = nameof(TaskOccurrence),
                EntityId = request.AssignmentPlanId?.ToString() ?? firstPlan.Id.ToString(),
                Summary = $"Generated {generated} scheduled task occurrence(s) across {activePlans.Count} assignment plan(s).",
                NewValues = new { GeneratedCount = generated, PlansEvaluatedCount = activePlans.Count }
            });
        }

        await _context.SaveChangesAsync(ct);

        string feedbackMsg;
        if (request.AssignmentPlanId.HasValue && activePlans.Count == 1)
        {
            var p = activePlans[0];
            if (generated > 0)
            {
                feedbackMsg = $"Generated {generated} task occurrence(s) for '{p.Title}'.";
            }
            else if (p.Frequency == RecurrenceFrequency.OneTime && (oneTimeAlreadyGenerated > 0 || skipped > 0 || p.LastOccurrenceDate.HasValue))
            {
                var occDate = (p.LastOccurrenceDate ?? p.StartDate).ToString("MMM d, yyyy");
                feedbackMsg = $"This One-Time assignment is already scheduled for {occDate}. No additional assessments were created.";
            }
            else
            {
                feedbackMsg = $"Assignment '{p.Title}' is up-to-date through {cutoff:yyyy-MM-dd} (Next occurrence: {p.NextOccurrenceDate:yyyy-MM-dd}).";
            }
        }
        else
        {
            if (generated == 0)
            {
                if (oneTimeAlreadyGenerated > 0)
                {
                    feedbackMsg = $"Evaluated {activePlans.Count} plan(s): All occurrences are up-to-date ({oneTimeAlreadyGenerated} one-time task(s) already generated, remaining recurring plan(s) up-to-date through {cutoff:yyyy-MM-dd}).";
                }
                else
                {
                    feedbackMsg = $"Evaluated {activePlans.Count} active plan(s): All scheduled occurrences are up-to-date through {cutoff:yyyy-MM-dd} (no new occurrences due within the specified horizon).";
                }
            }
            else
            {
                feedbackMsg = $"Recurrence engine generated {generated} new task occurrence(s) across {activePlans.Count} plan(s) ({skipped} existing skipped as up-to-date).";
            }
        }

        return new GenerateDueOccurrencesResult
        {
            GeneratedCount = generated,
            SkippedExistingCount = skipped,
            PlansEvaluatedCount = activePlans.Count,
            GeneratedOccurrenceTitles = titles,
            Message = feedbackMsg
        };
    }

    public async Task<List<ScheduleEventDto>> GetPlannerScheduleAsync(
        DateTime startDate,
        DateTime endDate,
        Guid? branchId = null,
        Guid? assigneeUserId = null,
        CancellationToken ct = default)
    {
        var start = startDate.Date;
        var end = endDate.Date;

        var query = _context.TaskOccurrences
            .Include(t => t.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Where(t => t.ScheduledDate >= start && t.ScheduledDate <= end)
            .AsQueryable();

        if (branchId.HasValue)
            query = query.Where(t => t.BranchId == branchId.Value);

        if (assigneeUserId.HasValue)
            query = query.Where(t => t.AssigneeUserId == assigneeUserId.Value);

        var occurrences = await query
            .OrderBy(t => t.ScheduledDate)
            .ThenBy(t => t.Title)
            .ToListAsync(ct);

        var now = DateTime.UtcNow.Date;
        var events = new List<ScheduleEventDto>();

        for (int i = 0; i < occurrences.Count; i++)
        {
            var occ = occurrences[i];
            var code = $"T-100{i + 1}";

            events.Add(new ScheduleEventDto
            {
                OccurrenceId = occ.Id,
                Code = code,
                Title = occ.Title,
                TemplateName = occ.TemplateVersion?.Template?.Name ?? "Assessment",
                TargetName = occ.TargetName,
                GradeName = occ.GradeName,
                SubjectName = occ.SubjectName,
                AssigneeName = occ.AssigneeName,
                ScheduledDate = occ.ScheduledDate,
                DueDate = occ.DueDate,
                Status = occ.Status.ToString(),
                ScorePercentage = occ.ScorePercentage,
                IsOverdue = occ.Status != TaskOccurrenceStatus.Approved && occ.Status != TaskOccurrenceStatus.Submitted && occ.DueDate.Date < now
            });
        }

        return events;
    }

    private async Task<TaskOccurrence?> GenerateOccurrenceForPlanAsync(
        AssignmentPlan plan,
        TemplateVersion publishedVersion,
        DateTime scheduledDate,
        string assigneeName,
        string gradeName,
        string sectionName,
        string subjectName,
        string targetTeacherName,
        CancellationToken ct)
    {
        Guid targetId = plan.TargetTeacherUserId
            ?? plan.ClassSectionId
            ?? plan.GradeClassId
            ?? plan.BranchId;

        string idempotencyKey = _recurrenceService.GenerateIdempotencyKey(plan.Id, plan.TargetType, targetId, scheduledDate);

        // Check if occurrence with this idempotency key already exists
        bool exists = await _context.TaskOccurrences.AnyAsync(t => t.IdempotencyKey == idempotencyKey, ct);
        if (exists)
        {
            _logger.LogInformation("Occurrence with key '{IdempotencyKey}' already exists. Skipping.", idempotencyKey);
            return null;
        }

        var cal = await GetSchoolCalendarAsync(plan.SchoolId, ct);
        DateTime dueDate = _recurrenceService.CalculateDueDate(scheduledDate, plan.DueDaysOffset, cal.Holidays, cal.WorkingDays);

        string targetName = plan.TargetType switch
        {
            AssessmentTargetType.Teacher => !string.IsNullOrEmpty(targetTeacherName) ? targetTeacherName : "Subject Teacher",
            AssessmentTargetType.Student => $"{gradeName}-{sectionName} Roster",
            AssessmentTargetType.Class => $"{gradeName}-{sectionName}",
            AssessmentTargetType.ClassSubject => $"{gradeName}-{sectionName} ({subjectName})",
            _ => plan.ScopeDescription
        };

        var occ = new TaskOccurrence
        {
            TenantId = plan.TenantId,
            SchoolId = plan.SchoolId,
            BranchId = plan.BranchId,
            AssignmentPlanId = plan.Id,
            TemplateVersionId = publishedVersion.Id,
            AssigneeUserId = plan.AssigneeUserId,
            AssigneeName = assigneeName,
            AcademicSessionId = plan.AcademicSessionId,
            GradeClassId = plan.GradeClassId,
            ClassSectionId = plan.ClassSectionId,
            SubjectId = plan.SubjectId,
            TargetId = targetId,
            SupervisorUserId = plan.SupervisorUserId,
            Title = plan.Title,
            TargetName = targetName,
            TargetType = plan.TargetType,
            GradeName = !string.IsNullOrEmpty(gradeName) ? $"{gradeName}{(string.IsNullOrEmpty(sectionName) ? "" : $"-{sectionName}")}" : string.Empty,
            SubjectName = subjectName,
            ExecutionMode = plan.ExecutionMode,
            Priority = plan.Priority,
            ScheduledDate = scheduledDate.Date,
            DueDate = dueDate.Date,
            Status = TaskOccurrenceStatus.Scheduled,
            IdempotencyKey = idempotencyKey
        };

        _context.TaskOccurrences.Add(occ);
        if (_notificationDispatcher != null)
        {
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = occ.TenantId,
                SchoolId = occ.SchoolId,
                BranchId = occ.BranchId,
                RecipientUserIds = new[] { occ.AssigneeUserId },
                Type = NotificationType.AssignmentCreated,
                Title = "New assessment assigned",
                Message = $"A new {occ.Title} task for {occ.TargetName} has been assigned to you.",
                RelatedEntityType = "TaskOccurrence",
                RelatedEntityId = occ.Id,
                DestinationUrl = $"/tasks/{occ.Id}",
                EventKeyPrefix = $"task-assigned:{occ.Id:N}"
            }, ct);
        }
        await _context.SaveChangesAsync(ct);

        // Target Expansion into AssessmentInstance(s)
        if (plan.TargetType == AssessmentTargetType.Student && (plan.ExecutionMode == "PerStudent" || plan.ExecutionMode == "Batch"))
        {
            // Point-in-time student roster expansion:
            // Query enrolled active students for the configured section, or across all sections in the selected grade
            List<StudentEnrollment> enrollments;
            if (plan.ClassSectionId.HasValue)
            {
                var rosterQuery = _context.StudentEnrollments
                    .Include(e => e.Student)
                    .Where(e => e.ClassSectionId == plan.ClassSectionId.Value && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                if (plan.AcademicSessionId.HasValue)
                    rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == plan.AcademicSessionId.Value);

                enrollments = await rosterQuery.ToListAsync(ct);
            }
            else if (plan.GradeClassId.HasValue)
            {
                var sectionIds = await _context.ClassSections
                    .Where(s => s.GradeClassId == plan.GradeClassId.Value && !s.IsDeleted)
                    .Select(s => s.Id)
                    .ToListAsync(ct);

                var rosterQuery = _context.StudentEnrollments
                    .Include(e => e.Student)
                    .Where(e => sectionIds.Contains(e.ClassSectionId) && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                if (plan.AcademicSessionId.HasValue)
                    rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == plan.AcademicSessionId.Value);

                enrollments = await rosterQuery.ToListAsync(ct);
            }
            else
            {
                enrollments = new List<StudentEnrollment>();
            }

            if (enrollments.Count > 0)
            {
                foreach (var enr in enrollments)
                {
                    var inst = new AssessmentInstance
                    {
                        TenantId = plan.TenantId,
                        SchoolId = plan.SchoolId,
                        BranchId = plan.BranchId,
                        TaskOccurrenceId = occ.Id,
                        TemplateVersionId = publishedVersion.Id,
                        TargetId = enr.StudentId,
                        TargetType = AssessmentTargetType.Student,
                        TargetDisplayName = $"{enr.Student?.FullName ?? "Student"} (Roll: {enr.Student?.RollNumber ?? "N/A"})",
                        EvaluatorUserId = plan.AssigneeUserId,
                        Status = AssessmentStatus.Draft,
                        AcademicSessionId = plan.AcademicSessionId,
                        ClassSectionId = enr.ClassSectionId,
                        SubjectId = plan.SubjectId
                    };

                    _context.AssessmentInstances.Add(inst);
                }
            }
            else
            {
                // Fallback single target placeholder instance if section/grade has no enrolled students
                var inst = new AssessmentInstance
                {
                    TenantId = plan.TenantId,
                    SchoolId = plan.SchoolId,
                    BranchId = plan.BranchId,
                    TaskOccurrenceId = occ.Id,
                    TemplateVersionId = publishedVersion.Id,
                    TargetId = targetId,
                    TargetType = plan.TargetType,
                    TargetDisplayName = targetName,
                    EvaluatorUserId = plan.AssigneeUserId,
                    Status = AssessmentStatus.Draft,
                    AcademicSessionId = plan.AcademicSessionId,
                    ClassSectionId = plan.ClassSectionId,
                    SubjectId = plan.SubjectId
                };

                _context.AssessmentInstances.Add(inst);
            }
        }
        else
        {
            // Single target instance (Teacher, Class, ClassSubject, or single Student)
            var inst = new AssessmentInstance
            {
                TenantId = plan.TenantId,
                SchoolId = plan.SchoolId,
                BranchId = plan.BranchId,
                TaskOccurrenceId = occ.Id,
                TemplateVersionId = publishedVersion.Id,
                TargetId = targetId,
                TargetType = plan.TargetType,
                TargetDisplayName = targetName,
                EvaluatorUserId = plan.AssigneeUserId,
                Status = AssessmentStatus.Draft,
                AcademicSessionId = plan.AcademicSessionId,
                ClassSectionId = plan.ClassSectionId,
                SubjectId = plan.SubjectId
            };

            _context.AssessmentInstances.Add(inst);
        }

        await _context.SaveChangesAsync(ct);
        return occ;
    }

    private async Task<AssignmentPlanDto> MapToDtoAsync(AssignmentPlan plan, CancellationToken ct)
    {
        string schoolName = string.Empty;
        var school = await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == plan.SchoolId, ct);
        if (school != null) schoolName = school.Name;

        string branchName = string.Empty;
        var branch = await _context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.Id == plan.BranchId, ct);
        if (branch != null) branchName = branch.Name;

        string sessionName = string.Empty;
        if (plan.AcademicSessionId.HasValue)
        {
            var session = await _context.AcademicSessions.FirstOrDefaultAsync(s => s.Id == plan.AcademicSessionId.Value, ct);
            if (session != null) sessionName = session.Name;
        }

        string assigneeName = string.Empty;
        var assignee = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == plan.AssigneeUserId, ct);
        if (assignee != null) assigneeName = assignee.FullName;

        string supervisorName = string.Empty;
        if (plan.SupervisorUserId.HasValue)
        {
            var sup = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == plan.SupervisorUserId.Value, ct);
            if (sup != null) supervisorName = sup.FullName;
        }

        string gradeName = string.Empty;
        if (plan.GradeClassId.HasValue)
        {
            var g = await _context.GradeClasses.FirstOrDefaultAsync(x => x.Id == plan.GradeClassId.Value, ct);
            if (g != null) gradeName = g.Name;
        }

        string sectionName = string.Empty;
        if (plan.ClassSectionId.HasValue)
        {
            var sec = await _context.ClassSections.FirstOrDefaultAsync(x => x.Id == plan.ClassSectionId.Value, ct);
            if (sec != null) sectionName = sec.SectionName;
        }

        string subjectName = string.Empty;
        if (plan.SubjectId.HasValue)
        {
            var sub = await _context.SubjectMasters.FirstOrDefaultAsync(x => x.Id == plan.SubjectId.Value, ct);
            if (sub != null) subjectName = sub.Name;
        }

        string teacherName = string.Empty;
        if (plan.TargetTeacherUserId.HasValue)
        {
            var t = await _context.DomainUsers.FirstOrDefaultAsync(x => x.Id == plan.TargetTeacherUserId.Value, ct);
            if (t != null) teacherName = t.FullName;
        }

        int totalOccurrences = plan.Occurrences != null && plan.Occurrences.Count > 0
            ? plan.Occurrences.Select(o => o.Id).Distinct().Count()
            : await _context.TaskOccurrences.CountAsync(o => o.AssignmentPlanId == plan.Id, ct);
        int completedOccurrences = plan.Occurrences != null && plan.Occurrences.Count > 0
            ? plan.Occurrences.Where(o => o.Status == TaskOccurrenceStatus.Approved || o.Status == TaskOccurrenceStatus.Submitted).Select(o => o.Id).Distinct().Count()
            : await _context.TaskOccurrences.CountAsync(o => o.AssignmentPlanId == plan.Id && (o.Status == TaskOccurrenceStatus.Approved || o.Status == TaskOccurrenceStatus.Submitted), ct);

        return new AssignmentPlanDto
        {
            Id = plan.Id,
            Title = plan.Title,
            Instructions = plan.Instructions,
            TemplateId = plan.TemplateId,
            TemplateCode = plan.Template?.Code ?? string.Empty,
            TemplateName = plan.Template?.Name ?? string.Empty,
            TemplateVersionNumber = 1,
            SchoolId = plan.SchoolId,
            SchoolName = schoolName,
            BranchId = plan.BranchId,
            BranchName = branchName,
            AcademicSessionId = plan.AcademicSessionId,
            AcademicSessionName = sessionName,
            AssigneeUserId = plan.AssigneeUserId,
            AssigneeName = assigneeName,
            SupervisorUserId = plan.SupervisorUserId,
            SupervisorName = supervisorName,
            TargetType = plan.TargetType.ToString(),
            GradeClassId = plan.GradeClassId,
            GradeName = gradeName,
            ClassSectionId = plan.ClassSectionId,
            SectionName = sectionName,
            SubjectId = plan.SubjectId,
            SubjectName = subjectName,
            TargetTeacherUserId = plan.TargetTeacherUserId,
            TargetTeacherName = teacherName,
            ScopeDescription = plan.ScopeDescription,
            ExecutionMode = plan.ExecutionMode,
            Priority = plan.Priority,
            Frequency = plan.Frequency.ToString(),
            RecurrenceRuleJson = plan.RecurrenceRuleJson,
            StartDate = plan.StartDate,
            EndDate = plan.EndDate,
            DueDaysOffset = plan.DueDaysOffset,
            IsActive = plan.IsActive,
            Status = plan.Status,
            LastOccurrenceDate = plan.LastOccurrenceDate,
            NextOccurrenceDate = plan.NextOccurrenceDate,
            TotalOccurrencesCount = totalOccurrences,
            CompletedOccurrencesCount = completedOccurrences,
            CreatedAtUtc = plan.CreatedAtUtc
        };
    }

    private void EnsureCanManageAssignments()
    {
        if (_tenantContext.IsPlatformAdmin) return;
        if (_tenantContext.HasRole(SystemRole.Owner) ||
            _tenantContext.HasRole(SystemRole.Principal) ||
            _tenantContext.HasRole(SystemRole.AcademicHead) ||
            _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
            _tenantContext.HasRole(SystemRole.SchoolAdmin))
        {
            return;
        }

        throw new UnauthorizedAccessException("Unauthorized: User does not have permission to manage assignment plans or recurrence schedules.");
    }

    private async Task<(HashSet<DayOfWeek> WorkingDays, HashSet<DateTime> Holidays, string? TimeZoneId)> GetSchoolCalendarAsync(
        Guid schoolId,
        CancellationToken ct)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.Id == schoolId && !s.IsDeleted)
            .Select(s => new { s.WorkingDays, s.HolidaysJson, s.TimeZoneId })
            .FirstOrDefaultAsync(ct);

        return (
            SchoolSettingsPolicyHelper.ParseWorkingDays(school?.WorkingDays),
            SchoolSettingsPolicyHelper.ParseHolidays(school?.HolidaysJson),
            school?.TimeZoneId
        );
    }
}
