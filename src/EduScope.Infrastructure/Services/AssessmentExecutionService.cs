using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Application.Services;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Academic;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Tasks;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class AssessmentExecutionService : IAssessmentExecutionService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly AssessmentScoreCalculator _scoreCalculator;
    private readonly IFeatureEntitlementService _entitlementService;
    private readonly IStudentEnrollmentService _studentEnrollmentService;
    private readonly ILogger<AssessmentExecutionService> _logger;
    private readonly INotificationDispatcher? _notificationDispatcher;
    private readonly IAuditService? _auditService;

    public AssessmentExecutionService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        AssessmentScoreCalculator scoreCalculator,
        IFeatureEntitlementService entitlementService,
        IStudentEnrollmentService studentEnrollmentService,
        ILogger<AssessmentExecutionService> logger,
        INotificationDispatcher? notificationDispatcher = null,
        IAuditService? auditService = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _scoreCalculator = scoreCalculator;
        _entitlementService = entitlementService;
        _studentEnrollmentService = studentEnrollmentService;
        _logger = logger;
        _notificationDispatcher = notificationDispatcher;
        _auditService = auditService;
    }

    public async Task<List<TaskDto>> GetTasksAsync(
        string? statusTab = null,
        Guid? branchId = null,
        Guid? assigneeUserId = null,
        CancellationToken ct = default)
    {
        var query = _context.TaskOccurrences
            .AsNoTracking()
            .AsQueryable();

        // Enforce fail-closed tenant, role, school, and branch scoping
        if (_tenantContext.TenantId == Guid.Empty || !_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return new List<TaskDto>();

        var uid = _tenantContext.UserId.Value;
        query = query.Where(t => t.TenantId == _tenantContext.TenantId);

        if (!_tenantContext.IsPlatformAdmin)
        {
            bool isOwner = _tenantContext.HasRole(SystemRole.Owner);
            bool isPrincipalOrHead = (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead)) && _tenantContext.SchoolId.HasValue;
            bool isBranchSup = (_tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD) || _tenantContext.HasRole(SystemRole.SchoolAdmin)) && _tenantContext.ActiveBranchId.HasValue;
            bool isCoord = _tenantContext.HasRole(SystemRole.Coordinator) && _tenantContext.ActiveBranchId.HasValue;

            var sid = _tenantContext.SchoolId;
            var bid = _tenantContext.ActiveBranchId;
            var nowUtc = DateTime.UtcNow;

            if (isOwner)
            {
                if (sid.HasValue)
                    query = query.Where(t => t.SchoolId == sid.Value);
            }
            else if (!sid.HasValue)
            {
                query = query.Where(_ => false);
            }
            else
            {
                var schoolId = sid.Value;
                query = query.Where(t =>
                    t.SchoolId == schoolId &&
                    (isPrincipalOrHead ||
                     (isBranchSup && (t.BranchId == bid!.Value ||
                         _context.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                             !g.IsDeleted && g.IsActive && g.UserId == uid && g.TenantId == t.TenantId &&
                             g.SchoolId == schoolId && g.BranchId == t.BranchId &&
                             (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                             (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc)))) ||
                     (isCoord && (t.BranchId == bid!.Value ||
                         _context.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                             !g.IsDeleted && g.IsActive && g.UserId == uid && g.TenantId == t.TenantId &&
                             g.SchoolId == schoolId && g.BranchId == t.BranchId &&
                             (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                             (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc))) &&
                      (t.AssigneeUserId == uid || t.TargetType != AssessmentTargetType.Teacher)) ||
                     (t.TargetType == AssessmentTargetType.Teacher && t.TargetId == uid)));
            }
        }

        // Self-target teacher observation release gate applies regardless of additional roles
        query = query.Where(t =>
            !(t.TargetType == AssessmentTargetType.Teacher && t.TargetId == uid) ||
            _context.AssessmentInstances.Any(a =>
                a.TaskOccurrenceId == t.Id &&
                a.TargetId == uid &&
                a.TargetType == AssessmentTargetType.Teacher &&
                a.Status == AssessmentStatus.Approved &&
                a.IsReleased));

        if (branchId.HasValue)
            query = query.Where(t => t.BranchId == branchId.Value);

        if (assigneeUserId.HasValue)
            query = query.Where(t => t.AssigneeUserId == assigneeUserId.Value);

        var today = SchoolDateTimeHelper.GetLocalToday();

        var occurrences = await query
            .OrderBy(t => t.IdempotencyKey.StartsWith("INIT_TASK_") ? 0 : 1)
            .ThenBy(t => t.IdempotencyKey)
            .ThenBy(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        var schoolIds = occurrences.Select(o => o.SchoolId).Distinct().ToList();
        var branchIds = occurrences.Select(o => o.BranchId).Distinct().ToList();
        var sectionIds = occurrences.Where(o => o.ClassSectionId.HasValue).Select(o => o.ClassSectionId!.Value).Distinct().ToList();
        var versionIds = occurrences.Select(o => o.TemplateVersionId).Distinct().ToList();
        var occIds = occurrences.Select(o => o.Id).ToList();

        var templateVersions = versionIds.Count > 0
            ? await _context.TemplateVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Include(v => v.Template)
                .Include(v => v.Criteria)
                .AsSplitQuery()
                .Where(v => versionIds.Contains(v.Id))
                .ToDictionaryAsync(v => v.Id, ct)
            : new Dictionary<Guid, Domain.Entities.Templates.TemplateVersion>();

        foreach (var occ in occurrences)
        {
            if (templateVersions.TryGetValue(occ.TemplateVersionId, out var tv))
            {
                occ.TemplateVersion = tv;
            }
        }

        var schools = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => schoolIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => branchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Name, ct);

        var sections = sectionIds.Count > 0
            ? await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => sectionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        var instanceSummaries = occIds.Count > 0
            ? await _context.AssessmentInstances
                .AsNoTracking()
                .Where(a => occIds.Contains(a.TaskOccurrenceId))
                .Select(a => new InstanceBucketSummary(
                    a.Id,
                    a.TaskOccurrenceId,
                    a.TargetId,
                    a.TargetType,
                    a.TargetDisplayName,
                    a.Status,
                    a.ReturnReason,
                    a.EvaluatorRemarks,
                    a.Responses.Any()))
                .ToListAsync(ct)
            : new List<InstanceBucketSummary>();

        var instancesByOcc = instanceSummaries
            .GroupBy(i => i.TaskOccurrenceId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var dtoList = new List<TaskDto>();
        for (int i = 0; i < occurrences.Count; i++)
        {
            var code = $"T-100{i + 1}";
            var occ = occurrences[i];
            instancesByOcc.TryGetValue(occ.Id, out var occInstances);
            dtoList.Add(MapToTaskDto(occ, code, schools, branches, sections, occInstances, today));
        }

        if (!string.IsNullOrWhiteSpace(statusTab))
        {
            dtoList = FilterTasksByTab(dtoList, statusTab, today);
        }

        return dtoList;
    }

    public async Task<TaskDto?> GetTaskByIdOrCodeAsync(string idOrCode, CancellationToken ct = default)
    {
        var (occ, code) = await ResolveOccurrenceByIdOrCodeAsync(idOrCode, ct);
        if (occ == null) return null;

        if (!await CanAccessTaskOccurrenceAsync(occ, ct))
            return null;

        var school = await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == occ.SchoolId, ct);
        var branch = await _context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.Id == occ.BranchId, ct);

        var schools = school != null ? new Dictionary<Guid, string> { [school.Id] = school.Name } : new Dictionary<Guid, string>();
        var branches = branch != null ? new Dictionary<Guid, string> { [branch.Id] = branch.Name } : new Dictionary<Guid, string>();
        var sections = occ.ClassSectionId.HasValue
            ? await _context.ClassSections.IgnoreQueryFilters()
                .Where(s => s.Id == occ.ClassSectionId.Value)
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();
        var occInstances = await _context.AssessmentInstances
            .AsNoTracking()
            .Where(a => a.TaskOccurrenceId == occ.Id)
            .Select(a => new InstanceBucketSummary(
                a.Id,
                a.TaskOccurrenceId,
                a.TargetId,
                a.TargetType,
                a.TargetDisplayName,
                a.Status,
                a.ReturnReason,
                a.EvaluatorRemarks,
                a.Responses.Any()))
            .ToListAsync(ct);

        return MapToTaskDto(occ, code, schools, branches, sections, occInstances, SchoolDateTimeHelper.GetLocalToday());
    }

    public async Task<TaskDetailDto?> GetTaskDetailsAsync(string idOrCode, Guid? instanceId = null, CancellationToken ct = default)
    {
        var (occ, code) = await ResolveOccurrenceByIdOrCodeAsync(idOrCode, ct);
        if (occ == null) return null;

        if (!await CanAccessTaskOccurrenceAsync(occ, ct))
            return null;

        var school = await _context.Schools.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == occ.SchoolId, ct);
        var branch = await _context.Branches.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.Id == occ.BranchId, ct);

        var schools = school != null ? new Dictionary<Guid, string> { [school.Id] = school.Name } : new Dictionary<Guid, string>();
        var branches = branch != null ? new Dictionary<Guid, string> { [branch.Id] = branch.Name } : new Dictionary<Guid, string>();

        // Load linked AssessmentInstances with TemplateVersion and Criteria for accurate response mapping
        var instances = await _context.AssessmentInstances
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Where(a => a.TaskOccurrenceId == occ.Id)
            .OrderBy(a => a.TargetDisplayName)
            .ToListAsync(ct);

        // Point-in-time student roster expansion for Per-Student / Batch student assessments
        if (occ.TargetType == AssessmentTargetType.Student &&
            (occ.ExecutionMode == "PerStudent" || occ.ExecutionMode == "Batch" || occ.TemplateVersion?.Template?.TargetType == AssessmentTargetType.Student) &&
            occ.TemplateVersionId != Guid.Empty)
        {
            bool needsRosterExpansion = instances.Count == 0 ||
                (instances.Count == 1 &&
                 instances[0].Responses.Count == 0 &&
                 (instances[0].TargetId == occ.GradeClassId || instances[0].TargetId == occ.TargetId || instances[0].TargetDisplayName == occ.TargetName));

            if (needsRosterExpansion)
            {
                List<StudentEnrollment> enrollments = new();
                if (occ.ClassSectionId.HasValue)
                {
                    var rosterQuery = _context.StudentEnrollments
                        .Include(e => e.Student)
                        .Where(e => e.ClassSectionId == occ.ClassSectionId.Value && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                    if (occ.AcademicSessionId.HasValue)
                        rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == occ.AcademicSessionId.Value);

                    enrollments = await rosterQuery.ToListAsync(ct);
                }
                else if (occ.GradeClassId.HasValue)
                {
                    var sectionIds = await _context.ClassSections
                        .Where(s => s.GradeClassId == occ.GradeClassId.Value && !s.IsDeleted)
                        .Select(s => s.Id)
                        .ToListAsync(ct);

                    var rosterQuery = _context.StudentEnrollments
                        .Include(e => e.Student)
                        .Where(e => sectionIds.Contains(e.ClassSectionId) && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                    if (occ.AcademicSessionId.HasValue)
                        rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == occ.AcademicSessionId.Value);

                    enrollments = await rosterQuery.ToListAsync(ct);
                }

                if (enrollments.Count > 0)
                {
                    // Safely remove placeholder dummy instance if it has 0 responses
                    if (instances.Count == 1 && instances[0].Responses.Count == 0)
                    {
                        _context.AssessmentInstances.Remove(instances[0]);
                        instances.Clear();
                    }

                    foreach (var enr in enrollments)
                    {
                        var studentInstance = new AssessmentInstance
                        {
                            TenantId = occ.TenantId,
                            SchoolId = occ.SchoolId,
                            BranchId = occ.BranchId,
                            TaskOccurrenceId = occ.Id,
                            TemplateVersionId = occ.TemplateVersionId,
                            TargetId = enr.StudentId,
                            TargetType = AssessmentTargetType.Student,
                            TargetDisplayName = $"{enr.Student?.FullName ?? "Student"} (Roll: {enr.Student?.RollNumber ?? "N/A"})",
                            EvaluatorUserId = occ.AssigneeUserId,
                            Status = AssessmentStatus.Draft,
                            AcademicSessionId = occ.AcademicSessionId,
                            ClassSectionId = enr.ClassSectionId,
                            SubjectId = occ.SubjectId
                        };

                        _context.AssessmentInstances.Add(studentInstance);
                        instances.Add(studentInstance);
                    }

                    await _context.SaveChangesAsync(ct);
                }
            }
        }
        else if (instances.Count == 0 && occ.TemplateVersionId != Guid.Empty)
        {
            var inst = new AssessmentInstance
            {
                TenantId = occ.TenantId,
                SchoolId = occ.SchoolId,
                BranchId = occ.BranchId,
                TaskOccurrenceId = occ.Id,
                TemplateVersionId = occ.TemplateVersionId,
                TargetId = occ.TargetId ?? occ.Id,
                TargetType = occ.TargetType,
                TargetDisplayName = occ.TargetName,
                EvaluatorUserId = occ.AssigneeUserId,
                Status = AssessmentStatus.Draft,
                AcademicSessionId = occ.AcademicSessionId,
                ClassSectionId = occ.ClassSectionId,
                SubjectId = occ.SubjectId
            };

            _context.AssessmentInstances.Add(inst);
            await _context.SaveChangesAsync(ct);
            instances.Add(inst);
        }

        // If expanded student instances exist, clean up and exclude any obsolete placeholder roster instance with 0 responses
        bool hasIndividualStudentInstances = instances.Any(i => i.TargetType == AssessmentTargetType.Student &&
            i.TargetDisplayName != null && i.TargetDisplayName.Contains("Roll:"));

        if (hasIndividualStudentInstances)
        {
            var placeholderInstances = instances
                .Where(i => i.Responses.Count == 0 &&
                            (i.TargetDisplayName == occ.TargetName ||
                             (i.TargetDisplayName != null && (i.TargetDisplayName.EndsWith("- Roster") || i.TargetDisplayName.Contains(" Roster")))))
                .ToList();

            if (placeholderInstances.Count > 0)
            {
                foreach (var ph in placeholderInstances)
                {
                    _context.AssessmentInstances.Remove(ph);
                    instances.Remove(ph);
                }
                await _context.SaveChangesAsync(ct);
            }
        }

        instances = instances
            .Where(i => ReviewEligibilityHelper.CanReadAssessmentInstance(i, _tenantContext))
            .ToList();

        var instanceDtos = new List<AssessmentInstanceDto>();
        foreach (var inst in instances)
        {
            instanceDtos.Add(await MapToInstanceDtoAsync(inst, ct));
        }

        // Reject forged or cross-occurrence instanceId explicitly instead of falling back
        if (instanceId.HasValue && instanceId.Value != Guid.Empty && !instances.Any(i => i.Id == instanceId.Value))
        {
            return null;
        }

        // Build Criteria Tree with existing responses from the target primary instance:
        // Priority 1: Explicitly requested instanceId (e.g. from supervisory inspection or student selection)
        // Priority 2: Active Draft or Returned instance requiring action
        // Priority 3: First available instance
        var primaryInstance = (instanceId.HasValue ? instances.FirstOrDefault(i => i.Id == instanceId.Value) : null)
            ?? instances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft || i.Status == AssessmentStatus.Returned)
            ?? instances.FirstOrDefault();
        var criteria = occ.TemplateVersion?.Criteria?.ToList() ?? new List<TemplateCriterion>();
        var responseMap = primaryInstance?.Responses?.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last()) ?? new Dictionary<Guid, AssessmentResponse>();
        var criteriaTree = TaskCriterionTreeMapper.BuildCriteriaTree(criteria, responseMap);

        // Determine evaluator execution rights:
        // Only the assigned evaluator (or platform admin in break-glass support) can execute/edit draft responses
        bool isEvaluator = _tenantContext.IsPlatformAdmin ||
            (_tenantContext.UserId.HasValue &&
             (occ.AssigneeUserId == _tenantContext.UserId.Value ||
              instances.Any(i => i.EvaluatorUserId == _tenantContext.UserId.Value)));

        bool canExecute = isEvaluator &&
            (occ.Status == TaskOccurrenceStatus.Scheduled ||
             occ.Status == TaskOccurrenceStatus.InProgress ||
             occ.Status == TaskOccurrenceStatus.Returned ||
             instances.Any(i => i.Status == AssessmentStatus.Draft || i.Status == AssessmentStatus.Returned));

        var instanceSummaries = instances.Select(a => new InstanceBucketSummary(
            a.Id,
            a.TaskOccurrenceId,
            a.TargetId,
            a.TargetType,
            a.TargetDisplayName,
            a.Status,
            a.ReturnReason,
            a.EvaluatorRemarks,
            a.Responses != null && a.Responses.Count > 0)).ToList();

        var sections = occ.ClassSectionId.HasValue
            ? await _context.ClassSections.IgnoreQueryFilters()
                .Where(s => s.Id == occ.ClassSectionId.Value)
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        string? academicSessionName = occ.AcademicSessionId.HasValue
            ? await _context.AcademicSessions.IgnoreQueryFilters()
                .Where(s => s.Id == occ.AcademicSessionId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct)
            : null;

        var taskDto = MapToTaskDto(occ, code, schools, branches, sections, instanceSummaries, SchoolDateTimeHelper.GetLocalToday(), academicSessionName);
        return new TaskDetailDto(taskDto, instanceDtos, criteriaTree, canExecute, isEvaluator);
    }

    public async Task<AssessmentInstanceDto?> GetAssessmentInstanceAsync(Guid instanceId, CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null) return null;

        if (!ReviewEligibilityHelper.CanReadAssessmentInstance(inst, _tenantContext))
            return null;

        return await MapToInstanceDtoAsync(inst, ct);
    }

    public async Task<AssessmentInstanceDto> SaveDraftAssessmentAsync(
        Guid instanceId,
        SaveAssessmentDraftRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.Responses)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Include(a => a.TaskOccurrence)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        // Tenant Isolation Check (fail-closed if no active tenant context, including PlatformAdmin without support context)
        if (_tenantContext.TenantId == Guid.Empty || inst.TenantId != _tenantContext.TenantId)
            throw new System.Security.SecurityException("Cross-tenant assessment modification rejected.");

        if (inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.Approved)
            throw new InvalidOperationException($"Assessment is in '{inst.Status}' status and cannot be edited as draft.");

        // Evaluator Authorization Check: Only designated evaluator within current school/branch scope can modify assessment draft
        bool isAssignedEvaluator = _tenantContext.IsPlatformAdmin ||
            (_tenantContext.UserId.HasValue &&
             (inst.EvaluatorUserId == _tenantContext.UserId.Value ||
              (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == _tenantContext.UserId.Value)) &&
             await HasCurrentEvaluatorScopeAsync(inst.TenantId, inst.SchoolId, inst.BranchId, _tenantContext.UserId.Value, ct));

        if (!isAssignedEvaluator)
        {
            throw new UnauthorizedAccessException("Unauthorized: Only the designated evaluator assigned to this assessment can edit or save draft responses.");
        }

        var criteria = inst.TemplateVersion?.Criteria?.ToList() ?? new List<TemplateCriterion>();
        var criteriaById = criteria.ToDictionary(c => c.Id);
        var criteriaByCodeLookup = criteria.ToLookup(c => c.Code, StringComparer.OrdinalIgnoreCase);

        // Upsert responses
        var existingResponseMap = inst.Responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last());

        var attachmentMap = await ResolveAndLinkAttachmentsAsync(
            inst,
            request.Responses.Select(r => r.AttachmentFileId),
            ct);

        foreach (var input in request.Responses)
        {
            var targetCriterionId = input.CriterionId;
            if (targetCriterionId == Guid.Empty && !string.IsNullOrWhiteSpace(input.CriterionCode))
            {
                var matches = criteriaByCodeLookup[input.CriterionCode].ToList();
                if (matches.Count == 1)
                {
                    targetCriterionId = matches[0].Id;
                    input.CriterionId = matches[0].Id;
                }
                else if (matches.Count > 1)
                {
                    throw new InvalidOperationException($"Criterion code '{input.CriterionCode}' is ambiguous because multiple criteria share this code in template version '{inst.TemplateVersionId}'. Please supply CriterionId.");
                }
                else
                {
                    throw new InvalidOperationException($"Criterion code '{input.CriterionCode}' was not found in template version '{inst.TemplateVersionId}'.");
                }
            }

            if (targetCriterionId == Guid.Empty)
            {
                continue;
            }

            if (!criteriaById.TryGetValue(targetCriterionId, out var criterion))
            {
                throw new InvalidOperationException($"Criterion ID '{targetCriterionId}' does not belong to the template version assigned to this assessment.");
            }

            // Exclude structural heading nodes (NoneGroup or Informational) from individual stored responses
            if (criterion.ScoringMode == CriterionScoringMode.NoneGroup || criterion.ResponseType == CriterionResponseType.Informational)
            {
                continue;
            }

            var resolvedFileName = input.AttachmentFileId.HasValue && attachmentMap.TryGetValue(input.AttachmentFileId.Value, out var mappedName)
                ? mappedName
                : null;

            if (existingResponseMap.TryGetValue(targetCriterionId, out var existing))
            {
                existing.NumericScore = input.NumericScore;
                existing.StringValue = input.StringValue;
                existing.IsNotApplicable = input.IsNotApplicable;
                existing.NotApplicableReason = input.NotApplicableReason;
                existing.Remarks = input.Remarks;
                existing.AttachmentFileId = input.AttachmentFileId;
                existing.AttachmentFileName = resolvedFileName;
            }
            else
            {
                var newResp = new AssessmentResponse
                {
                    TenantId = inst.TenantId,
                    AssessmentInstanceId = inst.Id,
                    CriterionId = targetCriterionId,
                    NumericScore = input.NumericScore,
                    StringValue = input.StringValue,
                    IsNotApplicable = input.IsNotApplicable,
                    NotApplicableReason = input.NotApplicableReason,
                    Remarks = input.Remarks,
                    AttachmentFileId = input.AttachmentFileId,
                    AttachmentFileName = resolvedFileName
                };
                _context.AssessmentResponses.Add(newResp);
                if (!inst.Responses.Contains(newResp))
                {
                    inst.Responses.Add(newResp);
                }
                existingResponseMap[targetCriterionId] = newResp;
            }
        }

        inst.EvaluatorRemarks = !string.IsNullOrWhiteSpace(request.EvaluatorRemarks) ? request.EvaluatorRemarks : request.Remarks;
        inst.Status = AssessmentStatus.Draft;

        // Calculate interim score
        if (criteria.Count > 0)
        {
            var calc = _scoreCalculator.Calculate(criteria, inst.Responses.GroupBy(r => r.CriterionId).Select(g => g.Last()).ToList());
            inst.RawScoreEarned = calc.RawScoreEarned;
            inst.MaxScorePossible = calc.MaxScorePossible;
            inst.NormalizedPercentage = calc.NormalizedPercentage;
        }

        // Update task occurrence status to InProgress (stage DraftStarted only on first transition from Scheduled)
        if (inst.TaskOccurrence != null && inst.TaskOccurrence.Status == TaskOccurrenceStatus.Scheduled)
        {
            inst.TaskOccurrence.Status = TaskOccurrenceStatus.InProgress;
            _auditService?.Stage(new AuditEntryRequest
            {
                TenantId = inst.TenantId,
                SchoolId = inst.SchoolId,
                BranchId = inst.BranchId,
                Action = "Assessment.DraftStarted",
                Category = "Assessment",
                EntityType = nameof(AssessmentInstance),
                EntityId = inst.Id.ToString(),
                Summary = $"Started draft assessment for {inst.TargetDisplayName} ({inst.TaskOccurrence.Title}).",
                OldValues = new { Status = nameof(TaskOccurrenceStatus.Scheduled) },
                NewValues = new { Status = nameof(AssessmentStatus.Draft) }
            });
        }

        await _context.SaveChangesAsync(ct);
        return await MapToInstanceDtoAsync(inst, ct);
    }

    public async Task<AssessmentInstanceDto> SubmitAssessmentAsync(
        Guid instanceId,
        SubmitAssessmentRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.Responses)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Include(a => a.TaskOccurrence)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        // Tenant Isolation Check (fail-closed if no active tenant context, including PlatformAdmin without support context)
        if (_tenantContext.TenantId == Guid.Empty || inst.TenantId != _tenantContext.TenantId)
            throw new System.Security.SecurityException("Cross-tenant assessment submission rejected.");

        if (inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.Approved)
            throw new InvalidOperationException($"Assessment has already been {inst.Status}.");

        // Evaluator Authorization Check: Only designated evaluator within current school/branch scope can submit assessment
        bool isAssignedEvaluator = _tenantContext.IsPlatformAdmin ||
            (_tenantContext.UserId.HasValue &&
             (inst.EvaluatorUserId == _tenantContext.UserId.Value ||
              (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == _tenantContext.UserId.Value)) &&
             await HasCurrentEvaluatorScopeAsync(inst.TenantId, inst.SchoolId, inst.BranchId, _tenantContext.UserId.Value, ct));

        if (!isAssignedEvaluator)
        {
            throw new UnauthorizedAccessException("Unauthorized: Only the designated evaluator assigned to this assessment can submit responses.");
        }

        var criteria = inst.TemplateVersion?.Criteria?.ToList() ?? new List<TemplateCriterion>();
        if (criteria.Count == 0)
            throw new InvalidOperationException("Assessment cannot be submitted because the assigned template version has no criteria.");

        var criteriaById = criteria.ToDictionary(c => c.Id);
        var criteriaByCodeLookup = criteria.ToLookup(c => c.Code, StringComparer.OrdinalIgnoreCase);

        // Upsert responses from request
        var existingResponseMap = inst.Responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last());

        var attachmentMap = await ResolveAndLinkAttachmentsAsync(
            inst,
            request.Responses.Select(r => r.AttachmentFileId),
            ct);

        foreach (var input in request.Responses)
        {
            var targetCriterionId = input.CriterionId;
            if (targetCriterionId == Guid.Empty && !string.IsNullOrWhiteSpace(input.CriterionCode))
            {
                var matches = criteriaByCodeLookup[input.CriterionCode].ToList();
                if (matches.Count == 1)
                {
                    targetCriterionId = matches[0].Id;
                    input.CriterionId = matches[0].Id;
                }
                else if (matches.Count > 1)
                {
                    throw new InvalidOperationException($"Criterion code '{input.CriterionCode}' is ambiguous because multiple criteria share this code in template version '{inst.TemplateVersionId}'. Please supply CriterionId.");
                }
                else
                {
                    throw new InvalidOperationException($"Criterion code '{input.CriterionCode}' was not found in template version '{inst.TemplateVersionId}'.");
                }
            }

            if (targetCriterionId == Guid.Empty)
            {
                continue;
            }

            if (!criteriaById.TryGetValue(targetCriterionId, out var criterion))
            {
                throw new InvalidOperationException($"Criterion ID '{targetCriterionId}' does not belong to the template version assigned to this assessment.");
            }

            // Exclude structural heading nodes (NoneGroup or Informational) from individual stored responses
            if (criterion.ScoringMode == CriterionScoringMode.NoneGroup || criterion.ResponseType == CriterionResponseType.Informational)
            {
                continue;
            }

            var resolvedFileName = input.AttachmentFileId.HasValue && attachmentMap.TryGetValue(input.AttachmentFileId.Value, out var mappedName)
                ? mappedName
                : null;

            if (existingResponseMap.TryGetValue(targetCriterionId, out var existing))
            {
                existing.NumericScore = input.NumericScore;
                existing.StringValue = input.StringValue;
                existing.IsNotApplicable = input.IsNotApplicable;
                existing.NotApplicableReason = input.NotApplicableReason;
                existing.Remarks = input.Remarks;
                existing.AttachmentFileId = input.AttachmentFileId;
                existing.AttachmentFileName = resolvedFileName;
            }
            else
            {
                var newResp = new AssessmentResponse
                {
                    TenantId = inst.TenantId,
                    AssessmentInstanceId = inst.Id,
                    CriterionId = targetCriterionId,
                    NumericScore = input.NumericScore,
                    StringValue = input.StringValue,
                    IsNotApplicable = input.IsNotApplicable,
                    NotApplicableReason = input.NotApplicableReason,
                    Remarks = input.Remarks,
                    AttachmentFileId = input.AttachmentFileId,
                    AttachmentFileName = resolvedFileName
                };
                _context.AssessmentResponses.Add(newResp);
                if (!inst.Responses.Contains(newResp))
                {
                    inst.Responses.Add(newResp);
                }
                existingResponseMap[targetCriterionId] = newResp;
            }
        }

        // Validate required criteria — STRICTLY EXCLUDING structural headings (NoneGroup or Informational)
        var currentResponseMap = inst.Responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.Last());
        foreach (var crit in criteria.Where(c => c.IsRequired && c.ScoringMode != CriterionScoringMode.NoneGroup && c.ResponseType != CriterionResponseType.Informational))
        {
            if (!currentResponseMap.TryGetValue(crit.Id, out var resp))
            {
                throw new InvalidOperationException($"Criterion '{crit.Code}: {crit.Title}' must be answered before submission.");
            }

            if (resp.IsNotApplicable)
            {
                if (!crit.AllowNotApplicable)
                {
                    throw new InvalidOperationException($"Criterion '{crit.Code}: {crit.Title}' does not allow Not Applicable.");
                }
                if (string.IsNullOrWhiteSpace(resp.NotApplicableReason))
                {
                    throw new InvalidOperationException($"A reason is required when marking criterion '{crit.Code}: {crit.Title}' as Not Applicable.");
                }
            }
            else
            {
                bool hasAnswer = resp.NumericScore.HasValue || !string.IsNullOrWhiteSpace(resp.StringValue);
                if (!hasAnswer && crit.ScoringMode != CriterionScoringMode.Derived)
                {
                    throw new InvalidOperationException($"Criterion '{crit.Code}: {crit.Title}' must be answered before submission.");
                }

                if (crit.ResponseType == CriterionResponseType.NumericMarks && resp.NumericScore.HasValue)
                {
                    var min = crit.MinScore;
                    var max = crit.MaxScore > 0 ? crit.MaxScore : 100m;
                    if (resp.NumericScore.Value < min || resp.NumericScore.Value > max)
                    {
                        throw new InvalidOperationException($"Score {resp.NumericScore.Value} for criterion '{crit.Code}: {crit.Title}' must be between {min:F2} and {max:F2}.");
                    }
                }
                else if (crit.ResponseType == CriterionResponseType.Percentage && resp.NumericScore.HasValue)
                {
                    if (resp.NumericScore.Value < 0m || resp.NumericScore.Value > 100m)
                    {
                        throw new InvalidOperationException($"Percentage score {resp.NumericScore.Value} for criterion '{crit.Code}: {crit.Title}' must be between 0% and 100%.");
                    }
                }

                if (crit.RequireRemarks && string.IsNullOrWhiteSpace(resp.Remarks))
                {
                    throw new InvalidOperationException($"Specific remarks are required for criterion '{crit.Code}: {crit.Title}'.");
                }
            }
        }

        var wasReturned = inst.Status == AssessmentStatus.Returned;
        // Capture approval policy snapshot on first entry into review workflow; preserve on resubmission
        if (!inst.SubmittedAtUtc.HasValue)
        {
            var schoolMode = await _context.Schools.IgnoreQueryFilters()
                .Where(s => s.Id == inst.SchoolId)
                .Select(s => s.ApprovalMode)
                .FirstOrDefaultAsync(ct);
            if (!Enum.IsDefined(schoolMode)) schoolMode = ApprovalMode.SingleTier;
            inst.ApprovalPolicySnapshot = schoolMode;
            inst.RequiredApprovalTiers = schoolMode == ApprovalMode.TwoTier ? 2 : 1;
        }
        inst.CurrentApprovalTier = 1;

        // Authoritative server-side score calculation
        var calc = _scoreCalculator.Calculate(criteria, inst.Responses.GroupBy(r => r.CriterionId).Select(g => g.Last()).ToList());
        inst.RawScoreEarned = calc.RawScoreEarned;
        inst.MaxScorePossible = calc.MaxScorePossible;
        inst.NormalizedPercentage = calc.NormalizedPercentage;
        inst.EvaluatorRemarks = !string.IsNullOrWhiteSpace(request.EvaluatorRemarks) ? request.EvaluatorRemarks : request.Remarks;
        inst.Status = AssessmentStatus.Submitted;
        inst.SubmittedAtUtc = DateTime.UtcNow;

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = inst.TenantId,
            SchoolId = inst.SchoolId,
            BranchId = inst.BranchId,
            Action = wasReturned ? "Assessment.Resubmitted" : "Assessment.Submitted",
            Category = "Assessment",
            EntityType = nameof(AssessmentInstance),
            EntityId = inst.Id.ToString(),
            Summary = wasReturned
                ? $"Resubmitted assessment for {inst.TargetDisplayName} ({inst.TaskOccurrence?.Title ?? "Assessment"}) for review."
                : $"Submitted assessment for {inst.TargetDisplayName} ({inst.TaskOccurrence?.Title ?? "Assessment"}) for review.",
            OldValues = new { Status = wasReturned ? nameof(AssessmentStatus.Returned) : nameof(AssessmentStatus.Draft) },
            NewValues = new { Status = nameof(AssessmentStatus.Submitted), NormalizedPercentage = inst.NormalizedPercentage }
        });

        // Quota check & consumption: ensure monthly assessment quota
        await _entitlementService.EnsureWithinQuotaAsync(inst.TenantId, LimitKey.MaxAssessmentsPerMonth, 1, ct);

        // Update parent TaskOccurrence
        if (inst.TaskOccurrence != null)
        {
            var allInstances = await _context.AssessmentInstances
                .Where(a => a.TaskOccurrenceId == inst.TaskOccurrenceId)
                .ToListAsync(ct);

            bool allSubmittedOrApproved = allInstances.All(a => a.Id == inst.Id || a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview || a.Status == AssessmentStatus.Approved);
            if (allSubmittedOrApproved)
            {
                bool anyUnderReview = allInstances.Any(a => a.Id != inst.Id && a.Status == AssessmentStatus.UnderReview);
                inst.TaskOccurrence.Status = anyUnderReview ? TaskOccurrenceStatus.UnderReview : TaskOccurrenceStatus.Submitted;
                inst.TaskOccurrence.SubmittedAtUtc = DateTime.UtcNow;
                inst.TaskOccurrence.ReturnReason = null;

                // Average score across all submitted instances in this occurrence
                var scores = allInstances
                    .Where(a => a.Id == inst.Id ? inst.NormalizedPercentage.HasValue : a.NormalizedPercentage.HasValue)
                    .Select(a => a.Id == inst.Id ? inst.NormalizedPercentage!.Value : a.NormalizedPercentage!.Value)
                    .ToList();

                if (scores.Count > 0)
                {
                    inst.TaskOccurrence.ScorePercentage = Math.Round(scores.Average(), 2);
                }
            }
            else if (allInstances.Any(a => a.Id != inst.Id && a.Status == AssessmentStatus.Returned))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Returned;
            }
            else
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.InProgress;
                inst.TaskOccurrence.ReturnReason = null;
            }
        }

        if (_notificationDispatcher != null)
        {
            var eligibleReviewers = await NotificationRecipientResolver.ResolveEligibleReviewersAsync(_context, inst, ct);
            if (eligibleReviewers.Count > 0)
            {
                var taskTitle = inst.TaskOccurrence?.Title ?? "assessment";
                var reviewTitle = inst.RequiredApprovalTiers == 2
                    ? "Assessment waiting for Tier 1 review"
                    : "Assessment waiting for your review";
                await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = inst.TenantId,
                    SchoolId = inst.SchoolId,
                    BranchId = inst.BranchId,
                    RecipientUserIds = eligibleReviewers,
                    Type = NotificationType.ReviewAwaitingAction,
                    Title = reviewTitle,
                    Message = $"{inst.TargetDisplayName}'s {taskTitle} is waiting for your review.",
                    RelatedEntityType = "AssessmentInstance",
                    RelatedEntityId = inst.Id,
                    DestinationUrl = $"/reviews?instanceId={inst.Id}",
                    EventKeyPrefix = $"review-awaiting:{inst.Id:N}:t{inst.CurrentApprovalTier}:{inst.SubmittedAtUtc:yyyyMMddHHmmss}"
                }, ct);
            }
        }

        await _context.SaveChangesAsync(ct);
        return await MapToInstanceDtoAsync(inst, ct);
    }

    public async Task<StudentBatchRosterDto?> GetStudentBatchRosterAsync(Guid taskOccurrenceId, CancellationToken ct = default)
    {
        var occ = await _context.TaskOccurrences
            .Include(t => t.TemplateVersion)
            .FirstOrDefaultAsync(t => t.Id == taskOccurrenceId, ct);

        if (occ == null) return null;

        // Enforce role-based and branch-based supervisory/evaluator scoping
        if (!await CanAccessTaskOccurrenceAsync(occ, ct))
        {
            return null;
        }

        var instances = await _context.AssessmentInstances
            .Include(a => a.Responses)
            .Where(a => a.TaskOccurrenceId == taskOccurrenceId)
            .ToListAsync(ct);

        // If instances need expansion (empty or placeholder dummy instance with 0 responses), auto-expand enrolled students!
        bool needsRosterExpansion = instances.Count == 0 ||
            (instances.Count == 1 &&
             instances[0].Responses.Count == 0 &&
             (instances[0].TargetId == occ.GradeClassId || instances[0].TargetId == occ.TargetId || instances[0].TargetDisplayName == occ.TargetName));

        if (needsRosterExpansion && occ.TemplateVersionId != Guid.Empty)
        {
            List<StudentEnrollment> enrollments = new();
            if (occ.ClassSectionId.HasValue)
            {
                var rosterQuery = _context.StudentEnrollments
                    .Include(e => e.Student)
                    .Where(e => e.ClassSectionId == occ.ClassSectionId.Value && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                if (occ.AcademicSessionId.HasValue)
                    rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == occ.AcademicSessionId.Value);

                enrollments = await rosterQuery.ToListAsync(ct);
            }
            else if (occ.GradeClassId.HasValue)
            {
                var sectionIds = await _context.ClassSections
                    .Where(s => s.GradeClassId == occ.GradeClassId.Value && !s.IsDeleted)
                    .Select(s => s.Id)
                    .ToListAsync(ct);

                var rosterQuery = _context.StudentEnrollments
                    .Include(e => e.Student)
                    .Where(e => sectionIds.Contains(e.ClassSectionId) && e.Status == EnrollmentStatus.Active && !e.IsDeleted);

                if (occ.AcademicSessionId.HasValue)
                    rosterQuery = rosterQuery.Where(e => e.AcademicSessionId == occ.AcademicSessionId.Value);

                enrollments = await rosterQuery.ToListAsync(ct);
            }

            if (enrollments.Count > 0)
            {
                // Safely remove placeholder dummy instance if it has 0 responses
                if (instances.Count == 1 && instances[0].Responses.Count == 0)
                {
                    _context.AssessmentInstances.Remove(instances[0]);
                    instances.Clear();
                }

                foreach (var enr in enrollments)
                {
                    var inst = new AssessmentInstance
                    {
                        TenantId = occ.TenantId,
                        SchoolId = occ.SchoolId,
                        BranchId = occ.BranchId,
                        TaskOccurrenceId = occ.Id,
                        TemplateVersionId = occ.TemplateVersionId,
                        TargetId = enr.StudentId,
                        TargetType = AssessmentTargetType.Student,
                        TargetDisplayName = $"{enr.Student?.FullName ?? "Student"} (Roll: {enr.Student?.RollNumber ?? "N/A"})",
                        EvaluatorUserId = occ.AssigneeUserId,
                        Status = AssessmentStatus.Draft,
                        AcademicSessionId = occ.AcademicSessionId,
                        ClassSectionId = enr.ClassSectionId,
                        SubjectId = occ.SubjectId
                    };

                    _context.AssessmentInstances.Add(inst);
                    instances.Add(inst);
                }

                await _context.SaveChangesAsync(ct);
            }
        }

        var studentIds = instances.Select(a => a.TargetId).Distinct().ToList();
        var students = await _context.Students
            .Where(s => studentIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

        var studentItems = new List<StudentBatchRosterItemDto>();
        int completed = 0;
        int inProgress = 0;
        int pending = 0;

        foreach (var inst in instances)
        {
            students.TryGetValue(inst.TargetId, out var student);
            bool isComp = inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.Approved;
            bool hasDraft = inst.Responses != null && inst.Responses.Any(r => r.NumericScore.HasValue || !string.IsNullOrEmpty(r.StringValue) || r.IsNotApplicable);

            if (isComp) completed++;
            else if (hasDraft) inProgress++;
            else pending++;

            studentItems.Add(new StudentBatchRosterItemDto
            {
                StudentId = inst.TargetId,
                FullName = student?.FullName ?? inst.TargetDisplayName,
                RollNumber = student?.RollNumber ?? "N/A",
                AssessmentInstanceId = inst.Id,
                Status = inst.Status.ToString(),
                ScorePercentage = inst.NormalizedPercentage,
                HasDraftResponses = hasDraft,
                IsCompleted = isComp
            });
        }

        return new StudentBatchRosterDto
        {
            TaskOccurrenceId = occ.Id,
            TaskTitle = occ.Title,
            ClassSectionId = occ.ClassSectionId,
            GradeName = occ.GradeName,
            SectionName = string.Empty,
            SubjectName = occ.SubjectName,
            TotalStudents = studentItems.Count,
            CompletedCount = completed,
            InProgressCount = inProgress,
            PendingCount = pending,
            Students = studentItems.OrderBy(s => s.RollNumber).ToList()
        };
    }

    public async Task<int> BatchSaveDraftAsync(
        BatchSaveDraftRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var occ = await _context.TaskOccurrences.FirstOrDefaultAsync(t => t.Id == request.TaskOccurrenceId, ct);
        if (occ != null)
        {
            if (_tenantContext.TenantId == Guid.Empty || occ.TenantId != _tenantContext.TenantId)
                throw new System.Security.SecurityException("Cross-tenant batch assessment modification rejected.");

            bool isAssignedEvaluator = _tenantContext.IsPlatformAdmin ||
                (_tenantContext.UserId.HasValue &&
                 occ.AssigneeUserId == _tenantContext.UserId.Value &&
                 await HasCurrentEvaluatorScopeAsync(occ.TenantId, occ.SchoolId, occ.BranchId, _tenantContext.UserId.Value, ct));

            if (!isAssignedEvaluator)
                throw new UnauthorizedAccessException("Unauthorized: Only the designated evaluator assigned to this assessment can save batch drafts.");
        }

        int saved = 0;
        foreach (var item in request.Items)
        {
            Guid instanceId = item.AssessmentInstanceId ?? Guid.Empty;
            if (instanceId == Guid.Empty)
            {
                var found = await _context.AssessmentInstances
                    .FirstOrDefaultAsync(a => a.TaskOccurrenceId == request.TaskOccurrenceId && a.TargetId == item.StudentId, ct);
                if (found != null) instanceId = found.Id;
            }

            if (instanceId != Guid.Empty)
            {
                await SaveDraftAssessmentAsync(instanceId, new SaveAssessmentDraftRequest
                {
                    EvaluatorRemarks = item.EvaluatorRemarks,
                    Responses = item.Responses
                }, userEmail, ct);
                saved++;
            }
        }

        return saved;
    }

    public async Task<int> BatchSubmitAsync(
        BatchSubmitRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var occ = await _context.TaskOccurrences.FirstOrDefaultAsync(t => t.Id == request.TaskOccurrenceId, ct);
        if (occ != null)
        {
            if (_tenantContext.TenantId == Guid.Empty || occ.TenantId != _tenantContext.TenantId)
                throw new System.Security.SecurityException("Cross-tenant batch assessment submission rejected.");

            bool isAssignedEvaluator = _tenantContext.IsPlatformAdmin ||
                (_tenantContext.UserId.HasValue &&
                 occ.AssigneeUserId == _tenantContext.UserId.Value &&
                 await HasCurrentEvaluatorScopeAsync(occ.TenantId, occ.SchoolId, occ.BranchId, _tenantContext.UserId.Value, ct));

            if (!isAssignedEvaluator)
                throw new UnauthorizedAccessException("Unauthorized: Only the designated evaluator assigned to this assessment can submit batch assessments.");
        }

        var query = _context.AssessmentInstances
            .Where(a => a.TaskOccurrenceId == request.TaskOccurrenceId &&
                        a.Status != AssessmentStatus.Submitted &&
                        a.Status != AssessmentStatus.UnderReview &&
                        a.Status != AssessmentStatus.Approved);

        if (request.AssessmentInstanceIds != null && request.AssessmentInstanceIds.Count > 0)
        {
            query = query.Where(a => request.AssessmentInstanceIds.Contains(a.Id));
        }

        var toSubmit = await query.ToListAsync(ct);
        int submitted = 0;

        foreach (var inst in toSubmit)
        {
            try
            {
                var existingResp = await _context.AssessmentResponses.Where(r => r.AssessmentInstanceId == inst.Id).ToListAsync(ct);
                var inputs = existingResp.Select(r => new SaveResponseInput
                {
                    CriterionId = r.CriterionId,
                    NumericScore = r.NumericScore,
                    StringValue = r.StringValue,
                    IsNotApplicable = r.IsNotApplicable,
                    NotApplicableReason = r.NotApplicableReason,
                    Remarks = r.Remarks,
                    AttachmentFileId = r.AttachmentFileId,
                    AttachmentFileName = r.AttachmentFileName
                }).ToList();

                await SubmitAssessmentAsync(inst.Id, new SubmitAssessmentRequest
                {
                    EvaluatorRemarks = inst.EvaluatorRemarks,
                    Responses = inputs
                }, userEmail, ct);

                submitted++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to submit assessment instance '{InstanceId}' during batch submission", inst.Id);
            }
        }

        return submitted;
    }

    public async Task<List<AssessmentInstanceDto>> GetAssessmentsListAsync(
        string? status = null,
        Guid? branchId = null,
        Guid? evaluatorUserId = null,
        string? targetType = null,
        CancellationToken ct = default)
    {
        if (_tenantContext.TenantId == Guid.Empty || !_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return new List<AssessmentInstanceDto>();

        var uid = _tenantContext.UserId.Value;

        var query = _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(a => a.Responses)
            .Where(a => a.TenantId == _tenantContext.TenantId)
            .AsQueryable();

        // Self-target teacher observation release gate applies regardless of additional roles
        query = query.Where(a =>
            !(a.TargetType == AssessmentTargetType.Teacher && a.TargetId == uid) ||
            (a.Status == AssessmentStatus.Approved && a.IsReleased));

        if (!_tenantContext.IsPlatformAdmin)
        {
            bool isOwner = _tenantContext.HasRole(SystemRole.Owner);
            bool isPrincipalOrHead = (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead)) && _tenantContext.SchoolId.HasValue;
            bool isBranchSup = (_tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD) || _tenantContext.HasRole(SystemRole.SchoolAdmin)) && _tenantContext.ActiveBranchId.HasValue;
            bool isCoord = _tenantContext.HasRole(SystemRole.Coordinator) && _tenantContext.ActiveBranchId.HasValue;

            var sid = _tenantContext.SchoolId;
            var bid = _tenantContext.ActiveBranchId;
            var nowUtc = DateTime.UtcNow;

            if (isOwner)
            {
                if (sid.HasValue)
                    query = query.Where(a => a.SchoolId == sid.Value);
            }
            else if (!sid.HasValue)
            {
                query = query.Where(_ => false);
            }
            else
            {
                var schoolId = sid.Value;
                query = query.Where(a =>
                    a.SchoolId == schoolId &&
                    (isPrincipalOrHead ||
                     (isBranchSup && (a.BranchId == bid!.Value ||
                         _context.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                             !g.IsDeleted && g.IsActive && g.UserId == uid && g.TenantId == a.TenantId &&
                             g.SchoolId == schoolId && g.BranchId == a.BranchId &&
                             (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                             (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc)))) ||
                     (isCoord && (a.BranchId == bid!.Value ||
                         _context.UserScopeGrants.IgnoreQueryFilters().Any(g =>
                             !g.IsDeleted && g.IsActive && g.UserId == uid && g.TenantId == a.TenantId &&
                             g.SchoolId == schoolId && g.BranchId == a.BranchId &&
                             (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= nowUtc) &&
                             (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= nowUtc))) &&
                      (a.EvaluatorUserId == uid || (a.TaskOccurrence != null && a.TaskOccurrence.AssigneeUserId == uid) || a.TargetType != AssessmentTargetType.Teacher)) ||
                     (a.TargetType == AssessmentTargetType.Teacher && a.TargetId == uid && a.Status == AssessmentStatus.Approved && a.IsReleased)));
            }
        }

        if (branchId.HasValue)
            query = query.Where(a => a.BranchId == branchId.Value);

        if (evaluatorUserId.HasValue)
            query = query.Where(a => a.EvaluatorUserId == evaluatorUserId.Value);

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<AssessmentStatus>(status, true, out var ast))
            query = query.Where(a => a.Status == ast);

        if (!string.IsNullOrEmpty(targetType) && Enum.TryParse<AssessmentTargetType>(targetType, true, out var tt))
            query = query.Where(a => a.TargetType == tt);

        var list = (await query.OrderByDescending(a => a.CreatedAtUtc).ToListAsync(ct))
            .Where(a => ReviewEligibilityHelper.CanReadAssessmentInstance(a, _tenantContext))
            .ToList();

        var dtoList = new List<AssessmentInstanceDto>();
        foreach (var inst in list)
        {
            dtoList.Add(await MapToInstanceDtoAsync(inst, ct));
        }

        return dtoList;
    }

    private async Task<(TaskOccurrence? occ, string code)> ResolveOccurrenceByIdOrCodeAsync(string idOrCode, CancellationToken ct)
    {
        if (Guid.TryParse(idOrCode, out var guid))
        {
            var found = await _context.TaskOccurrences
                .Include(t => t.TemplateVersion)
                    .ThenInclude(v => v!.Template)
                .Include(t => t.TemplateVersion)
                    .ThenInclude(v => v!.Criteria)
                .FirstOrDefaultAsync(t => t.Id == guid, ct);

            return (found, found != null ? $"T-{found.Id.ToString()[..4].ToUpper()}" : "T-UNKNOWN");
        }

        // Resolving code like T-1001, T-1002, etc.
        var allOccurrences = await _context.TaskOccurrences
            .Include(t => t.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(t => t.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .OrderBy(t => t.IdempotencyKey.StartsWith("INIT_TASK_") ? 0 : 1)
            .ThenBy(t => t.IdempotencyKey)
            .ThenBy(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        for (int i = 0; i < allOccurrences.Count; i++)
        {
            var code = $"T-100{i + 1}";
            if (string.Equals(code, idOrCode, StringComparison.OrdinalIgnoreCase))
            {
                return (allOccurrences[i], code);
            }
        }

        return (null, idOrCode);
    }

    private sealed record InstanceBucketSummary(
        Guid Id,
        Guid TaskOccurrenceId,
        Guid TargetId,
        AssessmentTargetType TargetType,
        string TargetDisplayName,
        AssessmentStatus Status,
        string? ReturnReason,
        string? EvaluatorRemarks,
        bool HasResponses);

    private static List<TaskDto> FilterTasksByTab(List<TaskDto> tasks, string statusTab, DateTime today)
    {
        return statusTab.Trim().ToLowerInvariant() switch
        {
            "todo" or "to-do" or "pending" => tasks.Where(t => t.TaskBucket == "todo").ToList(),
            "in-progress" or "inprogress" => tasks.Where(t => t.TaskBucket == "in-progress").ToList(),
            "action-needed" or "actionneeded" => tasks.Where(t => t.TaskBucket == "action-needed").ToList(),
            "returned" => tasks.Where(t => t.TaskBucket == "action-needed" || t.Status == "Returned").ToList(),
            "completed" => tasks.Where(t => t.TaskBucket == "completed").ToList(),
            "submitted" => tasks.Where(t => t.Status == "Submitted" || t.Status == "UnderReview").ToList(),
            "approved" => tasks.Where(t => t.Status == "Approved").ToList(),
            "today" => tasks.Where(t => (t.ScheduledDate.Date == today || t.DueDate.Date == today) &&
                                        t.Status != "Approved" && t.Status != "Cancelled").ToList(),
            "upcoming" => tasks.Where(t => t.ScheduledDate.Date > today &&
                                           t.Status != "Submitted" && t.Status != "UnderReview" && t.Status != "Approved").ToList(),
            "overdue" => tasks.Where(t => t.DueDate.Date < today &&
                                          t.Status != "Submitted" && t.Status != "UnderReview" && t.Status != "Approved").ToList(),
            _ => tasks
        };
    }

    private TaskDto MapToTaskDto(
        TaskOccurrence occ,
        string code,
        Dictionary<Guid, string> schools,
        Dictionary<Guid, string> branches,
        Dictionary<Guid, string>? sections = null,
        List<InstanceBucketSummary>? instances = null,
        DateTime? localToday = null,
        string? academicSessionName = null)
    {
        schools.TryGetValue(occ.SchoolId, out var schoolName);
        branches.TryGetValue(occ.BranchId, out var branchName);
        string? sectionName = null;
        if (occ.ClassSectionId.HasValue && sections != null)
        {
            sections.TryGetValue(occ.ClassSectionId.Value, out sectionName);
        }

        var today = localToday ?? SchoolDateTimeHelper.GetLocalToday();
        var rawInstances = instances ?? new List<InstanceBucketSummary>();

        bool hasStudentRosterInstances = rawInstances.Any(i => i.TargetType == AssessmentTargetType.Student &&
            !string.IsNullOrEmpty(i.TargetDisplayName) && i.TargetDisplayName.Contains("Roll:"));

        var effectiveInstances = hasStudentRosterInstances
            ? rawInstances.Where(i => i.HasResponses ||
                (i.TargetDisplayName != occ.TargetName &&
                 !(i.TargetDisplayName != null && (i.TargetDisplayName.EndsWith("- Roster") || i.TargetDisplayName.Contains(" Roster")))))
                .ToList()
            : rawInstances;

        bool isBatch = string.Equals(occ.ExecutionMode, "PerStudent", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(occ.ExecutionMode, "Batch", StringComparison.OrdinalIgnoreCase) ||
                       effectiveInstances.Count > 1;

        int totalInst = effectiveInstances.Count;
        int draftInst = effectiveInstances.Count(i => i.Status == AssessmentStatus.Draft);
        int submittedInst = effectiveInstances.Count(i => i.Status == AssessmentStatus.Submitted || i.Status == AssessmentStatus.UnderReview);
        int returnedInst = effectiveInstances.Count(i => i.Status == AssessmentStatus.Returned);
        int approvedInst = effectiveInstances.Count(i => i.Status == AssessmentStatus.Approved);

        bool hasSavedWork = occ.Status == TaskOccurrenceStatus.InProgress ||
            effectiveInstances.Any(i => i.HasResponses || !string.IsNullOrWhiteSpace(i.EvaluatorRemarks));

        bool isCompletedOcc = occ.Status == TaskOccurrenceStatus.Submitted ||
                              occ.Status == TaskOccurrenceStatus.UnderReview ||
                              occ.Status == TaskOccurrenceStatus.Approved ||
                              occ.Status == TaskOccurrenceStatus.Cancelled;

        bool isUpcoming = occ.ScheduledDate.Date > today && !isCompletedOcc;
        bool isOverdue = occ.DueDate.Date < today && !isCompletedOcc;

        string taskBucket;
        if (isBatch)
        {
            if (returnedInst > 0 || occ.Status == TaskOccurrenceStatus.Returned)
            {
                taskBucket = "action-needed";
            }
            else if ((totalInst > 0 && approvedInst == totalInst) || occ.Status == TaskOccurrenceStatus.Approved)
            {
                taskBucket = "completed";
            }
            else if ((totalInst > 0 && (submittedInst + approvedInst) == totalInst) ||
                     occ.Status == TaskOccurrenceStatus.Submitted ||
                     occ.Status == TaskOccurrenceStatus.UnderReview)
            {
                taskBucket = "completed";
            }
            else if (occ.Status == TaskOccurrenceStatus.InProgress || hasSavedWork || submittedInst > 0 || approvedInst > 0)
            {
                taskBucket = "in-progress";
            }
            else
            {
                taskBucket = "todo";
            }
        }
        else
        {
            if (occ.Status == TaskOccurrenceStatus.Returned || returnedInst > 0)
            {
                taskBucket = "action-needed";
            }
            else if (occ.Status == TaskOccurrenceStatus.Approved || approvedInst > 0)
            {
                taskBucket = "completed";
            }
            else if (occ.Status == TaskOccurrenceStatus.Submitted ||
                     occ.Status == TaskOccurrenceStatus.UnderReview ||
                     submittedInst > 0)
            {
                taskBucket = "completed";
            }
            else if (occ.Status == TaskOccurrenceStatus.InProgress || hasSavedWork)
            {
                taskBucket = "in-progress";
            }
            else
            {
                taskBucket = "todo";
            }
        }

        string effectiveStatus = occ.Status.ToString();
        if (isBatch && totalInst > 0)
        {
            if (returnedInst > 0)
            {
                effectiveStatus = nameof(TaskOccurrenceStatus.Returned);
            }
            else if (approvedInst == totalInst)
            {
                effectiveStatus = nameof(TaskOccurrenceStatus.Approved);
            }
            else if (submittedInst + approvedInst == totalInst)
            {
                effectiveStatus = nameof(TaskOccurrenceStatus.Submitted);
            }
            else if (hasSavedWork || submittedInst > 0 || approvedInst > 0)
            {
                effectiveStatus = nameof(TaskOccurrenceStatus.InProgress);
            }
        }
        else if (!isBatch && totalInst == 1)
        {
            var only = effectiveInstances[0];
            if (only.Status == AssessmentStatus.Returned) effectiveStatus = nameof(TaskOccurrenceStatus.Returned);
            else if (only.Status == AssessmentStatus.Approved) effectiveStatus = nameof(TaskOccurrenceStatus.Approved);
            else if (only.Status == AssessmentStatus.Submitted || only.Status == AssessmentStatus.UnderReview) effectiveStatus = nameof(TaskOccurrenceStatus.Submitted);
            else if (occ.Status == TaskOccurrenceStatus.Scheduled && hasSavedWork) effectiveStatus = nameof(TaskOccurrenceStatus.InProgress);
        }

        bool isSelfTeacherOcc = occ.TargetType == AssessmentTargetType.Teacher &&
                                  _tenantContext.UserId.HasValue &&
                                  occ.TargetId == _tenantContext.UserId.Value;

        var effectiveReturnReason = isSelfTeacherOcc
            ? null
            : (!string.IsNullOrWhiteSpace(occ.ReturnReason)
                ? occ.ReturnReason
                : effectiveInstances.FirstOrDefault(i => i.Status == AssessmentStatus.Returned && !string.IsNullOrWhiteSpace(i.ReturnReason))?.ReturnReason);

        Guid? activeInstanceId = effectiveInstances.FirstOrDefault(i => i.Status == AssessmentStatus.Returned)?.Id
            ?? effectiveInstances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft && (i.HasResponses || !string.IsNullOrWhiteSpace(i.EvaluatorRemarks)))?.Id
            ?? effectiveInstances.FirstOrDefault(i => i.Status == AssessmentStatus.Draft)?.Id
            ?? effectiveInstances.FirstOrDefault()?.Id;

        var criteria = occ.TemplateVersion?.Criteria ?? new List<TemplateCriterion>();
        var criteriaDtos = criteria
            .OrderBy(c => c.DisplayOrder)
            .Select(c =>
            {
                var parent = c.ParentId.HasValue ? criteria.FirstOrDefault(p => p.Id == c.ParentId.Value) : null;
                return new TaskCriterionDto(
                    Code: c.Code,
                    Title: c.Title,
                    ParentCode: parent?.Code,
                    ResponseType: c.ResponseType.ToString(),
                    ScoringMode: c.ScoringMode.ToString(),
                    MaxScore: c.MaxScore,
                    Weight: c.Weight,
                    IsRequired: c.IsRequired,
                    DisplayOrder: c.DisplayOrder,
                    CriterionId: c.Id
                );
            })
            .ToList();

        return new TaskDto(
            Id: occ.Id.ToString(),
            Code: code,
            Title: occ.Title,
            TemplateCode: occ.TemplateVersion?.Template?.Code ?? "TMP-101",
            TemplateName: occ.TemplateVersion?.Template?.Name ?? "Classroom Observation",
            TemplateVersion: occ.TemplateVersion?.VersionNumber ?? 1,
            AssigneeName: occ.AssigneeName,
            TargetName: occ.TargetName,
            TargetType: occ.TargetType.ToString(),
            GradeName: occ.GradeName,
            SubjectName: occ.SubjectName,
            ScheduledDate: occ.ScheduledDate,
            DueDate: occ.DueDate,
            Status: effectiveStatus,
            ScorePercentage: occ.ScorePercentage,
            Remarks: occ.Remarks,
            SchoolName: schoolName ?? "Greenfield Public School",
            BranchName: branchName ?? "Main Campus",
            Criteria: criteriaDtos,
            AssignmentPlanId: occ.AssignmentPlanId,
            TemplateVersionId: occ.TemplateVersionId,
            TargetId: occ.TargetId,
            AssigneeUserId: occ.AssigneeUserId,
            ExecutionMode: occ.ExecutionMode,
            Priority: occ.Priority,
            ReturnReason: effectiveReturnReason,
            TaskBucket: taskBucket,
            IsBatch: isBatch,
            TotalInstancesCount: totalInst,
            DraftInstancesCount: draftInst,
            SubmittedInstancesCount: submittedInst,
            ReturnedInstancesCount: returnedInst,
            ApprovedInstancesCount: approvedInst,
            HasSavedWork: hasSavedWork,
            IsUpcoming: isUpcoming,
            IsOverdue: isOverdue,
            ActiveInstanceId: activeInstanceId,
            SectionName: sectionName,
            AcademicSessionName: academicSessionName
        );
    }

    private async Task<AssessmentInstanceDto> MapToInstanceDtoAsync(AssessmentInstance inst, CancellationToken ct)
    {
        var userIds = new HashSet<Guid> { inst.EvaluatorUserId };
        if (inst.ReviewedByUserId.HasValue) userIds.Add(inst.ReviewedByUserId.Value);
        if (inst.ApprovedByUserId.HasValue) userIds.Add(inst.ApprovedByUserId.Value);
        if (inst.AcknowledgedByUserId.HasValue) userIds.Add(inst.AcknowledgedByUserId.Value);

        var usersById = await _context.DomainUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        usersById.TryGetValue(inst.EvaluatorUserId, out var evaluatorName);
        string reviewerName = string.Empty;
        if (inst.ReviewedByUserId.HasValue)
            usersById.TryGetValue(inst.ReviewedByUserId.Value, out reviewerName!);
        string? approvedByName = null;
        if (inst.ApprovedByUserId.HasValue && usersById.TryGetValue(inst.ApprovedByUserId.Value, out var abn))
            approvedByName = abn;
        string? ackByName = null;
        if (inst.AcknowledgedByUserId.HasValue && usersById.TryGetValue(inst.AcknowledgedByUserId.Value, out var akn))
            ackByName = akn;

        string? studentFullName = null;
        string? studentRollNumber = null;
        if (inst.TargetType == AssessmentTargetType.Student && inst.TargetId != Guid.Empty)
        {
            var studentInfo = await _context.Students.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == inst.TargetId)
                .Select(s => new { s.FullName, s.RollNumber })
                .FirstOrDefaultAsync(ct);
            if (studentInfo != null)
            {
                studentFullName = studentInfo.FullName;
                studentRollNumber = AssessmentPrintMetadataHelper.NormalizeRollNumber(studentInfo.RollNumber);
            }
        }
        var (resolvedStudentName, resolvedStudentRoll) = AssessmentPrintMetadataHelper.ExtractStudentIdentity(
            inst.TargetDisplayName, studentFullName, studentRollNumber);

        string? sectionName = null;
        var effectiveSectionId = inst.ClassSectionId ?? inst.TaskOccurrence?.ClassSectionId;
        if (effectiveSectionId.HasValue)
        {
            sectionName = await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == effectiveSectionId.Value)
                .Select(s => s.SectionName)
                .FirstOrDefaultAsync(ct);
        }

        string? academicSessionName = null;
        var effectiveSessionId = inst.AcademicSessionId ?? inst.TaskOccurrence?.AcademicSessionId;
        if (effectiveSessionId.HasValue)
        {
            academicSessionName = await _context.AcademicSessions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => s.Id == effectiveSessionId.Value)
                .Select(s => s.Name)
                .FirstOrDefaultAsync(ct);
        }

        var branchTzId = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => b.Id == inst.BranchId)
            .Select(b => b.TimeZoneId)
            .FirstOrDefaultAsync(ct);
        var schoolTz = SchoolDateTimeHelper.ResolveTimeZone(branchTzId);
        DateTime? ConvertUtcToLocal(DateTime? utc) => utc.HasValue
            ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc), schoolTz)
            : null;

        var criteria = inst.TemplateVersion?.Criteria?.ToList()
            ?? await _context.TemplateCriteria.Where(c => c.TemplateVersionId == inst.TemplateVersionId).ToListAsync(ct);
        var respDtos = new List<AssessmentResponseDto>();

        if (inst.Responses != null)
        {
            var uniqueResponses = inst.Responses.GroupBy(r => r.CriterionId).Select(g => g.Last());
            foreach (var r in uniqueResponses)
            {
                var crit = criteria.FirstOrDefault(c => c.Id == r.CriterionId);
                respDtos.Add(new AssessmentResponseDto
                {
                    Id = r.Id,
                    CriterionId = r.CriterionId,
                    CriterionCode = crit?.Code ?? string.Empty,
                    CriterionTitle = crit?.Title ?? string.Empty,
                    ResponseType = crit?.ResponseType.ToString() ?? "Rating1To5",
                    ScoringMode = crit?.ScoringMode.ToString() ?? "Direct",
                    MaxScore = crit?.MaxScore ?? 5,
                    Weight = crit?.Weight ?? 1,
                    IsRequired = crit?.IsRequired ?? false,
                    NumericScore = r.NumericScore,
                    StringValue = r.StringValue,
                    IsNotApplicable = r.IsNotApplicable,
                    NotApplicableReason = r.NotApplicableReason,
                    Remarks = r.Remarks,
                    AttachmentFileId = r.AttachmentFileId,
                    AttachmentFileName = r.AttachmentFileName
                });
            }
        }

        var eligibility = ReviewEligibilityHelper.Evaluate(inst, _tenantContext);
        bool canViewHistory = ReviewEligibilityHelper.CanViewInternalApprovalHistory(inst, _tenantContext);
        bool canViewReturnFeedback = ReviewEligibilityHelper.CanViewActionableReturnFeedback(inst, _tenantContext);
        var historyList = canViewHistory
            ? (inst.ApprovalHistory ?? new List<AssessmentApprovalHistory>())
                .OrderBy(h => h.DecidedAtUtc)
                .ToList()
            : new List<AssessmentApprovalHistory>();
        var latestReturn = canViewReturnFeedback
            ? (inst.ApprovalHistory ?? new List<AssessmentApprovalHistory>())
                .OrderBy(h => h.DecidedAtUtc)
                .LastOrDefault(h => h.Decision == ApprovalDecision.Returned)
            : null;

        return new AssessmentInstanceDto
        {
            Id = inst.Id,
            TaskOccurrenceId = inst.TaskOccurrenceId,
            TemplateVersionId = inst.TemplateVersionId,
            TargetId = inst.TargetId,
            TargetType = inst.TargetType.ToString(),
            TargetDisplayName = inst.TargetDisplayName,
            EvaluatorUserId = inst.EvaluatorUserId,
            EvaluatorName = evaluatorName ?? string.Empty,
            Status = inst.Status.ToString(),
            RawScoreEarned = inst.RawScoreEarned,
            MaxScorePossible = inst.MaxScorePossible,
            NormalizedPercentage = inst.NormalizedPercentage,
            EvaluatorRemarks = inst.EvaluatorRemarks,
            SubmittedAtUtc = inst.SubmittedAtUtc,
            ApprovedAtUtc = inst.ApprovedAtUtc,
            ApprovedByUserId = inst.ApprovedByUserId,
            ReviewRemarks = inst.ReviewRemarks,
            ReturnReason = canViewReturnFeedback ? inst.ReturnReason : null,
            ReviewedByUserId = canViewHistory ? inst.ReviewedByUserId : null,
            ReviewedByName = canViewHistory ? reviewerName : null,
            ReviewedAtUtc = canViewHistory ? inst.ReviewedAtUtc : null,
            ApprovalPolicySnapshot = inst.ApprovalPolicySnapshot.ToString(),
            RequiredApprovalTiers = inst.RequiredApprovalTiers,
            CurrentApprovalTier = inst.CurrentApprovalTier,
            ApprovalStatusLabel = eligibility.ApprovalStatusLabel,
            CanApprove = eligibility.CanApprove,
            CanReturn = eligibility.CanReturn,
            CannotReviewReason = eligibility.CannotReviewReason,
            ReturnedByName = canViewReturnFeedback ? latestReturn?.ReviewerName : null,
            ReturnedByRole = canViewReturnFeedback && latestReturn != null ? ReviewEligibilityHelper.FormatRoleDisplay(latestReturn.ReviewerRole) : null,
            GradeName = inst.TaskOccurrence?.GradeName,
            SectionName = sectionName,
            SubjectName = inst.TaskOccurrence?.SubjectName,
            StudentFullName = inst.TargetType == AssessmentTargetType.Student ? resolvedStudentName : null,
            StudentRollNumber = inst.TargetType == AssessmentTargetType.Student ? resolvedStudentRoll : null,
            AcademicSessionName = academicSessionName,
            ApprovedByName = approvedByName,
            ApprovedAtLocal = ConvertUtcToLocal(inst.ApprovedAtUtc),
            SubmittedAtLocal = ConvertUtcToLocal(inst.SubmittedAtUtc),
            IsReleased = inst.IsReleased,
            ReleasedAtLocal = ConvertUtcToLocal(inst.ReleasedAtUtc),
            IsAcknowledged = inst.AcknowledgedAtUtc.HasValue,
            AcknowledgedAtLocal = ConvertUtcToLocal(inst.AcknowledgedAtUtc),
            AcknowledgedByName = ackByName,
            TeacherReflectionNotes = inst.TeacherReflectionNotes,
            Responses = respDtos,
            ApprovalHistory = historyList.Select(h => new AssessmentApprovalHistoryDto
            {
                Id = h.Id,
                AssessmentInstanceId = h.AssessmentInstanceId,
                ApprovalTier = h.ApprovalTier,
                ReviewerUserId = h.ReviewerUserId,
                ReviewerName = h.ReviewerName,
                ReviewerRole = ReviewEligibilityHelper.FormatRoleDisplay(h.ReviewerRole),
                Decision = h.Decision.ToString(),
                Remarks = h.Remarks,
                PreviousStatus = h.PreviousStatus.ToString(),
                NextStatus = h.NextStatus.ToString(),
                PreviousTier = h.PreviousTier,
                NextTier = h.NextTier,
                DecidedAtUtc = h.DecidedAtUtc
            }).ToList()
        };
    }

    private async Task<bool> CanAccessTaskOccurrenceAsync(TaskOccurrence occ, CancellationToken ct)
    {
        if (!_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return false;

        if (_tenantContext.TenantId == Guid.Empty || occ.TenantId != _tenantContext.TenantId)
            return false;

        var uid = _tenantContext.UserId.Value;

        // Self-target teacher observation release gate applies regardless of additional roles
        if (occ.TargetType == AssessmentTargetType.Teacher && occ.TargetId == uid)
        {
            return await _context.AssessmentInstances.AnyAsync(a =>
                a.TaskOccurrenceId == occ.Id &&
                a.TargetId == uid &&
                a.TargetType == AssessmentTargetType.Teacher &&
                a.Status == AssessmentStatus.Approved &&
                a.IsReleased, ct);
        }

        if (_tenantContext.TenantId == Guid.Empty || occ.TenantId != _tenantContext.TenantId)
            return false;

        if (_tenantContext.IsPlatformAdmin)
            return true;

        if (_tenantContext.HasRole(SystemRole.Owner))
            return !_tenantContext.SchoolId.HasValue || occ.SchoolId == _tenantContext.SchoolId.Value;

        if (!_tenantContext.SchoolId.HasValue || occ.SchoolId != _tenantContext.SchoolId.Value)
            return false;

        if (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead))
            return true;

        bool hasBranchAccess = (_tenantContext.ActiveBranchId.HasValue && occ.BranchId == _tenantContext.ActiveBranchId.Value) ||
                               await HasExplicitBranchGrantAsync(uid, occ.TenantId, occ.SchoolId, occ.BranchId, ct);

        if (!hasBranchAccess)
            return false;

        if (_tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
            _tenantContext.HasRole(SystemRole.HOD) ||
            _tenantContext.HasRole(SystemRole.SchoolAdmin))
            return true;

        if (_tenantContext.HasRole(SystemRole.Coordinator) &&
            (occ.AssigneeUserId == uid || occ.TargetType != AssessmentTargetType.Teacher))
            return true;

        return false;
    }

    private async Task<bool> HasCurrentEvaluatorScopeAsync(Guid tenantId, Guid schoolId, Guid branchId, Guid userId, CancellationToken ct)
    {
        if (_tenantContext.TenantId == Guid.Empty || tenantId != _tenantContext.TenantId)
            return false;

        if (_tenantContext.IsPlatformAdmin)
            return true;

        if (_tenantContext.HasRole(SystemRole.Owner))
            return !_tenantContext.SchoolId.HasValue || schoolId == _tenantContext.SchoolId.Value;

        if (!_tenantContext.SchoolId.HasValue || schoolId != _tenantContext.SchoolId.Value)
            return false;

        bool hasQualifyingRole = _tenantContext.HasRole(SystemRole.Principal) ||
                                 _tenantContext.HasRole(SystemRole.AcademicHead) ||
                                 _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                                 _tenantContext.HasRole(SystemRole.HOD) ||
                                 _tenantContext.HasRole(SystemRole.Coordinator);
        if (!hasQualifyingRole)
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

    private static string GetApprovalStatusLabel(AssessmentInstance inst) => inst.Status switch
    {
        AssessmentStatus.Approved => "Approved",
        AssessmentStatus.Returned => "Returned for Correction",
        AssessmentStatus.Draft => "Draft",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 1 => "Awaiting Tier 1 Review",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 2 => "Awaiting Principal Approval",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview => "Awaiting Review",
        _ => inst.Status.ToString()
    };

    private async Task<Dictionary<Guid, string>> ResolveAndLinkAttachmentsAsync(
        AssessmentInstance inst,
        IEnumerable<Guid?> fileIds,
        CancellationToken ct)
    {
        var existingIds = inst.Responses
            .Where(r => r.AttachmentFileId.HasValue && r.AttachmentFileId.Value != Guid.Empty)
            .Select(r => r.AttachmentFileId!.Value)
            .ToHashSet();

        var linked = await EvidenceLinkingHelper.ValidateAndLinkAsync(
            _context,
            inst.TenantId,
            inst.SchoolId,
            inst.BranchId,
            _tenantContext.UserId ?? Guid.Empty,
            "AssessmentResponse",
            inst.Id,
            fileIds,
            existingIds,
            ct);

        return linked.ToDictionary(kv => kv.Key, kv => kv.Value.OriginalFileName);
    }
}
