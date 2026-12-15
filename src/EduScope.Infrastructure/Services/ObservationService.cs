using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Observations;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class ObservationService : IObservationService
{
    private const int MaxReflectionLength = 2000;
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly INotificationDispatcher? _notificationDispatcher;

    public ObservationService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        INotificationDispatcher? notificationDispatcher = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _notificationDispatcher = notificationDispatcher;
    }

    public async Task<List<ObservationSummaryDto>> GetTeacherObservationsAsync(
        ObservationFilter? filter = null,
        CancellationToken ct = default)
    {
        if (!_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return new List<ObservationSummaryDto>();

        var teacherId = _tenantContext.UserId.Value;

        var query = _context.AssessmentInstances
            .AsNoTracking()
            .Include(a => a.TaskOccurrence)
                .ThenInclude(t => t!.TemplateVersion)
                    .ThenInclude(v => v!.Template)
            .Where(a => a.TargetType == AssessmentTargetType.Teacher
                     && a.Status == AssessmentStatus.Approved
                     && a.IsReleased
                     && a.TargetId == teacherId);

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != Guid.Empty)
        {
            query = query.Where(a => a.TenantId == _tenantContext.TenantId);
        }

        if (filter?.BranchId.HasValue == true)
        {
            query = query.Where(a => a.BranchId == filter.BranchId.Value);
        }

        var status = filter?.Status?.Trim().ToLowerInvariant();
        if (status == "new" || status == "awaiting_acknowledgement")
        {
            query = query.Where(a => a.AcknowledgedAtUtc == null);
        }
        else if (status == "acknowledged")
        {
            query = query.Where(a => a.AcknowledgedAtUtc != null);
        }

        var instances = await query
            .OrderByDescending(a => a.ReleasedAtUtc ?? a.ApprovedAtUtc ?? a.CreatedAtUtc)
            .ToListAsync(ct);

        var summaries = await MapSummariesAsync(instances, isTeacherSelfView: true, ct);

        if (!string.IsNullOrWhiteSpace(filter?.Search))
        {
            var term = filter.Search.Trim();
            summaries = summaries.Where(s =>
                s.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.TemplateName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.EvaluatorName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.BranchName.Contains(term, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return summaries;
    }

    public async Task<ObservationDetailDto?> GetObservationDetailAsync(
        Guid assessmentInstanceId,
        CancellationToken ct = default)
    {
        var inst = await LoadDetailInstanceAsync(assessmentInstanceId, ct);
        if (inst == null)
            return null;

        if (inst.TargetType != AssessmentTargetType.Teacher || inst.Status != AssessmentStatus.Approved)
            return null;

        if (_tenantContext.TenantId == Guid.Empty || inst.TenantId != _tenantContext.TenantId)
            return null;

        // Self-target teacher observation: release gate and history confidentiality take precedence over any supervisory role
        if (ReviewEligibilityHelper.IsObservedTeacherSelf(inst, _tenantContext))
        {
            if (!inst.IsReleased)
                return null;

            return await MapDetailAsync(inst, isTargetTeacher: true, isSupervisor: false, ct);
        }

        bool isSupervisor = ReviewEligibilityHelper.HasSupervisoryAuthority(inst, _tenantContext);
        if (!isSupervisor)
            return null;

        return await MapDetailAsync(inst, isTargetTeacher: false, isSupervisor: true, ct);
    }

    public async Task<List<ObservationSummaryDto>> GetAwaitingReleaseObservationsAsync(
        ObservationFilter? filter = null,
        CancellationToken ct = default)
    {
        EnsureSupervisoryOrOversightRole();

        var query = BuildScopedSupervisoryQuery(filter)
            .Where(a => !a.IsReleased);

        var instances = await query
            .OrderByDescending(a => a.ApprovedAtUtc ?? a.CreatedAtUtc)
            .ToListAsync(ct);

        var summaries = await MapSummariesAsync(instances, isTeacherSelfView: false, ct);
        return ApplySearchFilter(summaries, filter?.Search);
    }

    public async Task<List<ObservationSummaryDto>> GetSupervisoryObservationsAsync(
        ObservationFilter? filter = null,
        CancellationToken ct = default)
    {
        EnsureSupervisoryOrOversightRole();

        var query = BuildScopedSupervisoryQuery(filter);

        var status = filter?.Status?.Trim().ToLowerInvariant();
        if (status == "awaiting_release")
        {
            query = query.Where(a => !a.IsReleased);
        }
        else if (status == "released")
        {
            query = query.Where(a => a.IsReleased);
        }
        else if (status == "acknowledged")
        {
            query = query.Where(a => a.IsReleased && a.AcknowledgedAtUtc != null);
        }
        else if (status == "awaiting_acknowledgement")
        {
            query = query.Where(a => a.IsReleased && a.AcknowledgedAtUtc == null);
        }

        var instances = await query
            .OrderByDescending(a => a.ReleasedAtUtc ?? a.ApprovedAtUtc ?? a.CreatedAtUtc)
            .ToListAsync(ct);

        var summaries = await MapSummariesAsync(instances, isTeacherSelfView: false, ct);
        return ApplySearchFilter(summaries, filter?.Search);
    }

    public async Task<ObservationSummaryDto> ReleaseObservationAsync(
        Guid assessmentInstanceId,
        string userEmail,
        CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
                .ThenInclude(t => t!.TemplateVersion)
                    .ThenInclude(v => v!.Template)
            .FirstOrDefaultAsync(a => a.Id == assessmentInstanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Observation '{assessmentInstanceId}' was not found.");

        if (!ReviewEligibilityHelper.CanReleaseObservation(inst, _tenantContext))
            throw new UnauthorizedAccessException("You are not authorized to release this observation.");

        if (inst.TargetType != AssessmentTargetType.Teacher)
            throw new InvalidOperationException("Only teacher-targeted observations can be released to a teacher. Student batch assessments are excluded.");

        if (inst.Status != AssessmentStatus.Approved)
            throw new InvalidOperationException($"Only finally approved observations can be released. Current status: '{inst.Status}'.");

        // Idempotent if already released: never rewrite original release timestamp/actor or duplicate audit
        if (inst.IsReleased)
        {
            var existing = await MapSummariesAsync(new List<AssessmentInstance> { inst }, isTeacherSelfView: false, ct);
            return existing.First();
        }

        var school = await _context.Schools.IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.Id == inst.SchoolId, ct);

        bool manualAllowed = inst.ReleasePolicySnapshot == ObservationReleaseMode.ManualRelease ||
                             school?.ObservationReleaseMode == ObservationReleaseMode.ManualRelease;
        if (!manualAllowed)
            throw new InvalidOperationException("Manual release is not enabled for this observation's school policy.");

        var releaser = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Email == userEmail, ct);
        var releaserId = releaser?.Id ?? _tenantContext.UserId ?? Guid.Empty;
        var now = DateTime.UtcNow;

        inst.IsReleased = true;
        inst.ReleasedAtUtc = now;
        inst.ReleasedByUserId = releaserId;
        inst.ReleasePolicySnapshot ??= ObservationReleaseMode.ManualRelease;

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = inst.TenantId,
            SchoolId = inst.SchoolId,
            BranchId = inst.BranchId,
            UserId = releaserId == Guid.Empty ? null : releaserId,
            UserEmail = userEmail,
            Action = "Observation.Released",
            EntityType = nameof(AssessmentInstance),
            EntityId = inst.Id.ToString(),
            OldValuesJson = "{\"IsReleased\":false}",
            NewValuesJson = $"{{\"IsReleased\":true,\"ReleasedByUserId\":\"{releaserId}\",\"ReleasedAtUtc\":\"{now:O}\"}}",
            TimestampUtc = now
        });

        if (_notificationDispatcher != null && inst.TargetId != Guid.Empty)
        {
            var titleText = inst.TaskOccurrence?.Title ?? "classroom observation";
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = inst.TenantId,
                SchoolId = inst.SchoolId,
                BranchId = inst.BranchId,
                RecipientUserIds = new[] { inst.TargetId },
                Type = NotificationType.ObservationReleased,
                Title = "Your observation feedback is ready",
                Message = $"Your {titleText} feedback has been released for your review.",
                RelatedEntityType = "AssessmentInstance",
                RelatedEntityId = inst.Id,
                DestinationUrl = $"/observations/{inst.Id}",
                EventKeyPrefix = $"obs-released:{inst.Id:N}"
            }, ct);
        }

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            var reloaded = await _context.AssessmentInstances
                .AsNoTracking()
                .Include(a => a.TaskOccurrence)
                    .ThenInclude(t => t!.TemplateVersion)
                        .ThenInclude(v => v!.Template)
                .FirstOrDefaultAsync(a => a.Id == assessmentInstanceId, ct);

            if (reloaded != null && reloaded.IsReleased)
            {
                var summaries = await MapSummariesAsync(new List<AssessmentInstance> { reloaded }, isTeacherSelfView: false, ct);
                return summaries.First();
            }

            throw new InvalidOperationException("This observation was modified concurrently. Please refresh and try again.");
        }

        var result = await MapSummariesAsync(new List<AssessmentInstance> { inst }, isTeacherSelfView: false, ct);
        return result.First();
    }

    public async Task<ObservationDetailDto> AcknowledgeObservationAsync(
        Guid assessmentInstanceId,
        AcknowledgeObservationRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var inst = await LoadDetailInstanceAsync(assessmentInstanceId, ct);
        if (inst == null)
            throw new KeyNotFoundException($"Observation '{assessmentInstanceId}' was not found.");

        if (_tenantContext.TenantId == Guid.Empty || inst.TenantId != _tenantContext.TenantId)
            throw new KeyNotFoundException($"Observation '{assessmentInstanceId}' was not found.");

        if (!_tenantContext.UserId.HasValue || inst.TargetId != _tenantContext.UserId.Value)
            throw new UnauthorizedAccessException("Only the target teacher may acknowledge this observation.");

        if (inst.TargetType != AssessmentTargetType.Teacher)
            throw new InvalidOperationException("Only teacher observations can be acknowledged.");

        if (inst.Status != AssessmentStatus.Approved || !inst.IsReleased)
            throw new InvalidOperationException("This observation is not yet released for teacher acknowledgement.");

        var trimmedNotes = string.IsNullOrWhiteSpace(request.ReflectionNotes)
            ? null
            : request.ReflectionNotes.Trim();

        if (trimmedNotes != null && trimmedNotes.Length > MaxReflectionLength)
            throw new InvalidOperationException($"Reflection notes cannot exceed {MaxReflectionLength} characters.");

        // Idempotent & immutable: never overwrite the original acknowledgement timestamp or reflection notes
        if (inst.AcknowledgedAtUtc.HasValue)
        {
            return await MapDetailAsync(inst, isTargetTeacher: true, isSupervisor: false, ct);
        }

        var now = DateTime.UtcNow;
        var teacherId = _tenantContext.UserId.Value;

        inst.AcknowledgedAtUtc = now;
        inst.AcknowledgedByUserId = teacherId;
        inst.TeacherReflectionNotes = trimmedNotes;

        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = inst.TenantId,
            SchoolId = inst.SchoolId,
            BranchId = inst.BranchId,
            UserId = teacherId,
            UserEmail = userEmail,
            Action = "Observation.Acknowledged",
            EntityType = nameof(AssessmentInstance),
            EntityId = inst.Id.ToString(),
            OldValuesJson = "{\"AcknowledgedAtUtc\":null}",
            NewValuesJson = $"{{\"AcknowledgedByUserId\":\"{teacherId}\",\"AcknowledgedAtUtc\":\"{now:O}\",\"HasReflection\":{(trimmedNotes != null ? "true" : "false")}}}",
            TimestampUtc = now
        });

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            var reloaded = await LoadDetailInstanceAsync(assessmentInstanceId, ct);
            if (reloaded != null && reloaded.AcknowledgedAtUtc.HasValue)
            {
                return await MapDetailAsync(reloaded, isTargetTeacher: true, isSupervisor: false, ct);
            }

            throw new InvalidOperationException("This observation was modified concurrently. Please refresh and try again.");
        }

        return await MapDetailAsync(inst, isTargetTeacher: true, isSupervisor: false, ct);
    }

    private IQueryable<AssessmentInstance> BuildScopedSupervisoryQuery(ObservationFilter? filter)
    {
        var query = _context.AssessmentInstances
            .AsNoTracking()
            .Include(a => a.TaskOccurrence)
                .ThenInclude(t => t!.TemplateVersion)
                    .ThenInclude(v => v!.Template)
            .Where(a => a.TargetType == AssessmentTargetType.Teacher && a.Status == AssessmentStatus.Approved);

        if (_tenantContext.TenantId == Guid.Empty || !_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return query.Where(a => false);

        var uid = _tenantContext.UserId.Value;
        query = query.Where(a => a.TenantId == _tenantContext.TenantId && a.TargetId != uid);

        bool isPrincipalOrAcademicHead = _tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead);
        bool isBranchSupervisor = _tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD) || _tenantContext.HasRole(SystemRole.SchoolAdmin);
        bool isOwner = _tenantContext.HasRole(SystemRole.Owner);

        if (_tenantContext.IsPlatformAdmin)
        {
            // TenantId already enforced above
        }
        else if (isOwner)
        {
            if (_tenantContext.SchoolId.HasValue)
                query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
        }
        else if (isPrincipalOrAcademicHead)
        {
            if (!_tenantContext.SchoolId.HasValue)
                return query.Where(a => false);
            query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
        }
        else if (isBranchSupervisor)
        {
            if (!_tenantContext.ActiveBranchId.HasValue)
                return query.Where(a => false);
            query = query.Where(a => a.BranchId == _tenantContext.ActiveBranchId.Value);
            if (_tenantContext.SchoolId.HasValue)
                query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
        }
        else
        {
            return query.Where(a => false);
        }

        if (filter?.BranchId.HasValue == true)
        {
            query = query.Where(a => a.BranchId == filter.BranchId.Value);
        }

        return query;
    }

    private void EnsureSupervisoryOrOversightRole()
    {
        bool allowed = _tenantContext.IsPlatformAdmin ||
                       _tenantContext.HasRole(SystemRole.Owner) ||
                       _tenantContext.HasRole(SystemRole.Principal) ||
                       _tenantContext.HasRole(SystemRole.AcademicHead) ||
                       _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
                       _tenantContext.HasRole(SystemRole.HOD) ||
                       _tenantContext.HasRole(SystemRole.SchoolAdmin);

        if (!allowed)
            throw new UnauthorizedAccessException("You do not have supervisory or oversight permission to view this observation list.");
    }

    private async Task<AssessmentInstance?> LoadDetailInstanceAsync(Guid assessmentInstanceId, CancellationToken ct)
    {
        return await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
                .ThenInclude(t => t!.TemplateVersion)
                    .ThenInclude(v => v!.Template)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .FirstOrDefaultAsync(a => a.Id == assessmentInstanceId, ct);
    }

    private async Task<List<ObservationSummaryDto>> MapSummariesAsync(
        List<AssessmentInstance> instances,
        bool isTeacherSelfView,
        CancellationToken ct)
    {
        if (instances.Count == 0)
            return new List<ObservationSummaryDto>();

        var schoolIds = instances.Select(i => i.SchoolId).Distinct().ToList();
        var branchIds = instances.Select(i => i.BranchId).Distinct().ToList();
        var userIds = instances.SelectMany(i => new[]
            {
                i.EvaluatorUserId,
                i.TargetId,
                i.ApprovedByUserId ?? Guid.Empty,
                i.ReleasedByUserId ?? Guid.Empty,
                i.AcknowledgedByUserId ?? Guid.Empty
            })
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        var schools = await _context.Schools.IgnoreQueryFilters()
            .Where(s => schoolIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .Where(b => branchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => new { b.Name, b.TimeZoneId }, ct);

        var users = await _context.DomainUsers.IgnoreQueryFilters()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var result = new List<ObservationSummaryDto>(instances.Count);
        foreach (var inst in instances)
        {
            schools.TryGetValue(inst.SchoolId, out var schoolName);
            branches.TryGetValue(inst.BranchId, out var branchInfo);
            var tzId = !string.IsNullOrWhiteSpace(branchInfo?.TimeZoneId) ? branchInfo!.TimeZoneId : SchoolDateTimeHelper.DefaultTimeZoneId;

            users.TryGetValue(inst.EvaluatorUserId, out var evalName);
            users.TryGetValue(inst.TargetId, out var teacherName);
            string? approvedByName = inst.ApprovedByUserId.HasValue && users.TryGetValue(inst.ApprovedByUserId.Value, out var an) ? an : null;
            string? releasedByName = inst.ReleasedByUserId.HasValue && users.TryGetValue(inst.ReleasedByUserId.Value, out var rn) ? rn : null;
            string? ackByName = inst.AcknowledgedByUserId.HasValue && users.TryGetValue(inst.AcknowledgedByUserId.Value, out var akn) ? akn : null;

            var occ = inst.TaskOccurrence;
            var template = inst.TemplateVersion?.Template ?? occ?.TemplateVersion?.Template;
            var obsDateUtc = occ?.ScheduledDate ?? inst.SubmittedAtUtc ?? inst.CreatedAtUtc;

            bool isHistorical = inst.IsReleased && !inst.ReleasedAtUtc.HasValue && !inst.ReleasedByUserId.HasValue;
            bool isTargetTeacher = isTeacherSelfView || (_tenantContext.UserId.HasValue && _tenantContext.UserId.Value == inst.TargetId);

            result.Add(new ObservationSummaryDto
            {
                AssessmentInstanceId = inst.Id,
                TaskOccurrenceId = inst.TaskOccurrenceId,
                Title = occ?.Title ?? template?.Name ?? "Classroom Observation",
                TemplateName = template?.Name ?? "Classroom Observation",
                ObservationDateUtc = obsDateUtc,
                ObservationLocalDate = ConvertToSchoolLocal(obsDateUtc, tzId),
                SchoolId = inst.SchoolId,
                SchoolName = schoolName ?? "School",
                BranchId = inst.BranchId,
                BranchName = branchInfo?.Name ?? "Campus",
                TimeZoneId = tzId,
                TeacherUserId = inst.TargetId,
                TeacherName = !string.IsNullOrWhiteSpace(inst.TargetDisplayName) ? inst.TargetDisplayName : (teacherName ?? "Teacher"),
                EvaluatorUserId = inst.EvaluatorUserId,
                EvaluatorName = evalName ?? "Coordinator",
                RawScoreEarned = inst.RawScoreEarned,
                MaxScorePossible = inst.MaxScorePossible,
                NormalizedPercentage = inst.NormalizedPercentage,
                Status = inst.Status.ToString(),
                ReleasePolicySnapshot = inst.ReleasePolicySnapshot?.ToString(),
                IsReleased = inst.IsReleased,
                ReleasedAtUtc = inst.ReleasedAtUtc,
                ReleasedAtLocal = inst.ReleasedAtUtc.HasValue ? ConvertToSchoolLocal(inst.ReleasedAtUtc.Value, tzId) : null,
                ReleasedByUserId = inst.ReleasedByUserId,
                ReleasedByName = releasedByName,
                IsHistoricalCompatibilityRecord = isHistorical,
                IsAcknowledged = inst.AcknowledgedAtUtc.HasValue,
                AcknowledgedAtUtc = inst.AcknowledgedAtUtc,
                AcknowledgedAtLocal = inst.AcknowledgedAtUtc.HasValue ? ConvertToSchoolLocal(inst.AcknowledgedAtUtc.Value, tzId) : null,
                AcknowledgedByUserId = inst.AcknowledgedByUserId,
                AcknowledgedByName = ackByName,
                TeacherReflectionNotes = inst.TeacherReflectionNotes,
                ApprovedAtUtc = inst.ApprovedAtUtc,
                ApprovedAtLocal = inst.ApprovedAtUtc.HasValue ? ConvertToSchoolLocal(inst.ApprovedAtUtc.Value, tzId) : null,
                ApprovedByName = approvedByName,
                EvaluatorRemarks = inst.EvaluatorRemarks,
                ReviewRemarks = inst.ReviewRemarks,
                CanRelease = !inst.IsReleased && ReviewEligibilityHelper.CanReleaseObservation(inst, _tenantContext),
                CanAcknowledge = isTargetTeacher && inst.IsReleased && !inst.AcknowledgedAtUtc.HasValue
            });
        }

        return result;
    }

    private async Task<ObservationDetailDto> MapDetailAsync(
        AssessmentInstance inst,
        bool isTargetTeacher,
        bool isSupervisor,
        CancellationToken ct)
    {
        var summary = (await MapSummariesAsync(new List<AssessmentInstance> { inst }, isTargetTeacher, ct)).First();
        var occ = inst.TaskOccurrence;
        var tv = inst.TemplateVersion ?? occ?.TemplateVersion;
        var criteria = tv?.Criteria?.ToList() ?? new List<Domain.Entities.Templates.TemplateCriterion>();
        var responses = inst.Responses.ToList();
        var responsesByCriterion = responses
            .GroupBy(r => r.CriterionId)
            .ToDictionary(g => g.Key, g => g.First());

        string? sectionName = null;
        var secId = inst.ClassSectionId ?? occ?.ClassSectionId;
        if (secId.HasValue)
        {
            sectionName = await _context.ClassSections.IgnoreQueryFilters()
                .Where(s => s.Id == secId.Value)
                .Select(s => s.SectionName)
                .FirstOrDefaultAsync(ct);
        }

        var detail = new ObservationDetailDto
        {
            AssessmentInstanceId = summary.AssessmentInstanceId,
            TaskOccurrenceId = summary.TaskOccurrenceId,
            Title = summary.Title,
            TemplateName = summary.TemplateName,
            ObservationDateUtc = summary.ObservationDateUtc,
            ObservationLocalDate = summary.ObservationLocalDate,
            SchoolId = summary.SchoolId,
            SchoolName = summary.SchoolName,
            BranchId = summary.BranchId,
            BranchName = summary.BranchName,
            TimeZoneId = summary.TimeZoneId,
            TeacherUserId = summary.TeacherUserId,
            TeacherName = summary.TeacherName,
            EvaluatorUserId = summary.EvaluatorUserId,
            EvaluatorName = summary.EvaluatorName,
            RawScoreEarned = summary.RawScoreEarned,
            MaxScorePossible = summary.MaxScorePossible,
            NormalizedPercentage = summary.NormalizedPercentage,
            Status = summary.Status,
            ReleasePolicySnapshot = summary.ReleasePolicySnapshot,
            IsReleased = summary.IsReleased,
            ReleasedAtUtc = summary.ReleasedAtUtc,
            ReleasedAtLocal = summary.ReleasedAtLocal,
            ReleasedByUserId = summary.ReleasedByUserId,
            ReleasedByName = summary.ReleasedByName,
            IsHistoricalCompatibilityRecord = summary.IsHistoricalCompatibilityRecord,
            IsAcknowledged = summary.IsAcknowledged,
            AcknowledgedAtUtc = summary.AcknowledgedAtUtc,
            AcknowledgedAtLocal = summary.AcknowledgedAtLocal,
            AcknowledgedByUserId = summary.AcknowledgedByUserId,
            AcknowledgedByName = summary.AcknowledgedByName,
            TeacherReflectionNotes = summary.TeacherReflectionNotes,
            ApprovedAtUtc = summary.ApprovedAtUtc,
            ApprovedAtLocal = summary.ApprovedAtLocal,
            ApprovedByName = summary.ApprovedByName,
            EvaluatorRemarks = summary.EvaluatorRemarks,
            ReviewRemarks = summary.ReviewRemarks,
            CanRelease = summary.CanRelease,
            CanAcknowledge = isTargetTeacher && inst.IsReleased && !inst.AcknowledgedAtUtc.HasValue,
            GradeName = occ?.GradeName,
            SectionName = sectionName,
            SubjectName = occ?.SubjectName,
            TemplateVersionNumber = tv?.VersionNumber,
            IsSupervisorView = isSupervisor && !isTargetTeacher,
            CriteriaTree = TaskCriterionTreeMapper.BuildCriteriaTree(criteria, responsesByCriterion),
            Responses = responses.Select(r => new AssessmentResponseDto
            {
                Id = r.Id,
                CriterionId = r.CriterionId,
                NumericScore = r.NumericScore,
                StringValue = r.StringValue,
                IsNotApplicable = r.IsNotApplicable,
                NotApplicableReason = r.NotApplicableReason,
                Remarks = r.Remarks,
                AttachmentFileId = r.AttachmentFileId,
                AttachmentFileName = r.AttachmentFileName
            }).ToList(),
            ApprovalHistory = ReviewEligibilityHelper.CanViewInternalApprovalHistory(inst, _tenantContext)
                ? inst.ApprovalHistory
                    .OrderBy(h => h.DecidedAtUtc)
                    .Select(h => new AssessmentApprovalHistoryDto
                    {
                        Id = h.Id,
                        AssessmentInstanceId = h.AssessmentInstanceId,
                        ApprovalTier = h.ApprovalTier,
                        ReviewerUserId = h.ReviewerUserId,
                        ReviewerName = h.ReviewerName,
                        ReviewerRole = h.ReviewerRole,
                        Decision = h.Decision.ToString(),
                        Remarks = h.Remarks,
                        PreviousStatus = h.PreviousStatus.ToString(),
                        NextStatus = h.NextStatus.ToString(),
                        PreviousTier = h.PreviousTier,
                        NextTier = h.NextTier,
                        DecidedAtUtc = h.DecidedAtUtc
                    }).ToList()
                : new List<AssessmentApprovalHistoryDto>()
        };

        return detail;
    }

    private static DateTime ConvertToSchoolLocal(DateTime dt, string timeZoneId)
    {
        var utc = dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);
        var tz = SchoolDateTimeHelper.ResolveTimeZone(timeZoneId);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
    }

    private static List<ObservationSummaryDto> ApplySearchFilter(List<ObservationSummaryDto> list, string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
            return list;

        var term = search.Trim();
        return list.Where(s =>
            s.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            s.TemplateName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            s.TeacherName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            s.EvaluatorName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            s.BranchName.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }
}
