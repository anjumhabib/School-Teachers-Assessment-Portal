using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class AssessmentReviewService : IAssessmentReviewService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly ILogger<AssessmentReviewService> _logger;
    private readonly INotificationDispatcher? _notificationDispatcher;
    private readonly IAuditService? _auditService;

    public AssessmentReviewService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        ILogger<AssessmentReviewService> logger,
        INotificationDispatcher? notificationDispatcher = null,
        IAuditService? auditService = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _logger = logger;
        _notificationDispatcher = notificationDispatcher;
        _auditService = auditService;
    }

    public async Task<List<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter filter, CancellationToken ct = default)
    {
        var query = _context.AssessmentInstances
            .AsNoTracking()
            .Where(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview)
            .AsQueryable();

        // Enforce role-based supervisory scoping
        bool isPrincipalOrAcademicHead = _tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead);
        bool isTier1Role = _tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD);
        bool isSchoolAdmin = _tenantContext.HasRole(SystemRole.SchoolAdmin);
        bool isOwner = _tenantContext.HasRole(SystemRole.Owner);

        if (_tenantContext.TenantId == Guid.Empty || !_tenantContext.UserId.HasValue || _tenantContext.UserId.Value == Guid.Empty)
            return new List<PendingReviewDto>();

        var uid = _tenantContext.UserId.Value;
        query = query.Where(a =>
            a.TenantId == _tenantContext.TenantId &&
            !(a.TargetType == AssessmentTargetType.Teacher && a.TargetId == uid));

        if (_tenantContext.IsPlatformAdmin)
        {
            if (_tenantContext.SchoolId.HasValue)
            {
                query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
            }
        }
        else
        {
            if (isOwner)
            {
                if (_tenantContext.SchoolId.HasValue)
                {
                    query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
                }
            }
            else if (isPrincipalOrAcademicHead)
            {
                if (!_tenantContext.SchoolId.HasValue)
                    return new List<PendingReviewDto>();
                query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
            }
            else if (isTier1Role || isSchoolAdmin)
            {
                if (!_tenantContext.ActiveBranchId.HasValue)
                    return new List<PendingReviewDto>();
                query = query.Where(a => a.BranchId == _tenantContext.ActiveBranchId.Value);
                if (_tenantContext.SchoolId.HasValue)
                    query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
            }
            else
            {
                // Regular teachers or coordinators without supervisory rights see nothing in the review queue
                return new List<PendingReviewDto>();
            }

            // Actionable tier filtering for academic reviewers
            if (isPrincipalOrAcademicHead && !isTier1Role)
            {
                query = query.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier >= 2);
            }
            else if (isTier1Role && !isPrincipalOrAcademicHead)
            {
                query = query.Where(a => a.RequiredApprovalTiers <= 1 || a.CurrentApprovalTier == 1);
            }
        }

        if (filter.BranchId.HasValue)
            query = query.Where(a => a.BranchId == filter.BranchId.Value);

        if (!string.IsNullOrEmpty(filter.TargetType) && Enum.TryParse<AssessmentTargetType>(filter.TargetType, true, out var tt))
            query = query.Where(a => a.TargetType == tt);

        var list = await query
            .OrderByDescending(a => a.SubmittedAtUtc)
            .Select(a => new
            {
                a.Id,
                a.TaskOccurrenceId,
                a.SchoolId,
                a.BranchId,
                a.EvaluatorUserId,
                a.ClassSectionId,
                a.TargetDisplayName,
                a.TargetType,
                a.NormalizedPercentage,
                a.SubmittedAtUtc,
                a.EvaluatorRemarks,
                a.Status,
                a.ApprovalPolicySnapshot,
                a.RequiredApprovalTiers,
                a.CurrentApprovalTier,
                OccClassSectionId = a.TaskOccurrence != null ? a.TaskOccurrence.ClassSectionId : null,
                OccTitle = a.TaskOccurrence != null ? a.TaskOccurrence.Title : null,
                OccGradeName = a.TaskOccurrence != null ? a.TaskOccurrence.GradeName : null,
                OccSubjectName = a.TaskOccurrence != null ? a.TaskOccurrence.SubjectName : null,
                TemplateName = a.TaskOccurrence != null && a.TaskOccurrence.TemplateVersion != null && a.TaskOccurrence.TemplateVersion.Template != null
                    ? a.TaskOccurrence.TemplateVersion.Template.Name
                    : null,
                TemplateCode = a.TaskOccurrence != null && a.TaskOccurrence.TemplateVersion != null && a.TaskOccurrence.TemplateVersion.Template != null
                    ? a.TaskOccurrence.TemplateVersion.Template.Code
                    : null
            })
            .ToListAsync(ct);

        var schoolIds = list.Select(a => a.SchoolId).Distinct().ToList();
        var branchIds = list.Select(a => a.BranchId).Distinct().ToList();
        var evaluatorIds = list.Select(a => a.EvaluatorUserId).Distinct().ToList();
        var sectionIds = list.Where(a => a.ClassSectionId.HasValue).Select(a => a.ClassSectionId!.Value)
            .Union(list.Where(a => a.OccClassSectionId.HasValue).Select(a => a.OccClassSectionId!.Value))
            .Distinct().ToList();

        var schools = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => schoolIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => branchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Name, ct);

        var users = await _context.DomainUsers
            .AsNoTracking()
            .Where(u => evaluatorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var sections = sectionIds.Count > 0
            ? await _context.ClassSections.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(s => sectionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        var dtos = new List<PendingReviewDto>(list.Count);
        for (int i = 0; i < list.Count; i++)
        {
            var inst = list[i];
            schools.TryGetValue(inst.SchoolId, out var sName);
            branches.TryGetValue(inst.BranchId, out var bName);
            users.TryGetValue(inst.EvaluatorUserId, out var evalName);

            string secName = string.Empty;
            if (inst.ClassSectionId.HasValue && sections.TryGetValue(inst.ClassSectionId.Value, out var s1))
            {
                secName = s1;
            }
            else if (inst.OccClassSectionId.HasValue && sections.TryGetValue(inst.OccClassSectionId.Value, out var s2))
            {
                secName = s2;
            }

            var taskCode = $"T-{inst.TaskOccurrenceId.ToString()[..4].ToUpper()}";

            dtos.Add(new PendingReviewDto
            {
                AssessmentInstanceId = inst.Id,
                TaskOccurrenceId = inst.TaskOccurrenceId,
                TaskCode = taskCode,
                TaskTitle = inst.OccTitle ?? "Assessment",
                TemplateName = inst.TemplateName ?? "Observation Rubric",
                TemplateCode = inst.TemplateCode ?? "TMP-101",
                EvaluatorName = evalName ?? "Coordinator",
                TargetName = inst.TargetDisplayName,
                TargetType = inst.TargetType.ToString(),
                GradeName = inst.OccGradeName ?? string.Empty,
                SectionName = secName,
                SubjectName = inst.OccSubjectName ?? string.Empty,
                NormalizedPercentage = inst.NormalizedPercentage,
                SubmittedAtUtc = inst.SubmittedAtUtc,
                EvaluatorRemarks = inst.EvaluatorRemarks,
                Status = inst.Status.ToString(),
                SchoolName = sName ?? "School",
                BranchName = bName ?? "Branch",
                ApprovalPolicySnapshot = inst.ApprovalPolicySnapshot.ToString(),
                RequiredApprovalTiers = inst.RequiredApprovalTiers,
                CurrentApprovalTier = inst.CurrentApprovalTier,
                ApprovalStatusLabel = GetApprovalStatusLabel(inst.Status, inst.RequiredApprovalTiers, inst.CurrentApprovalTier)
            });
        }

        return dtos;
    }

    public async Task<ReviewDetailDto?> GetReviewDetailAsync(Guid instanceId, CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            return null;

        EnsureSupervisoryAuthority(inst, "view supervisory review details for");

        var occ = inst.TaskOccurrence;
        var version = inst.TemplateVersion;
        var template = version?.Template;

        var schoolName = await _context.Schools.IgnoreQueryFilters()
            .Where(s => s.Id == inst.SchoolId)
            .Select(s => s.Name)
            .FirstOrDefaultAsync(ct) ?? "School";

        var branchName = await _context.Branches.IgnoreQueryFilters()
            .Where(b => b.Id == inst.BranchId)
            .Select(b => b.Name)
            .FirstOrDefaultAsync(ct) ?? "Branch";

        var sectionId = inst.ClassSectionId ?? occ?.ClassSectionId;
        var sectionName = sectionId.HasValue
            ? await _context.ClassSections.IgnoreQueryFilters()
                .Where(s => s.Id == sectionId.Value)
                .Select(s => s.SectionName)
                .FirstOrDefaultAsync(ct) ?? string.Empty
            : string.Empty;

        var userIds = new List<Guid> { inst.EvaluatorUserId };
        if (inst.ReviewedByUserId.HasValue) userIds.Add(inst.ReviewedByUserId.Value);

        var userNames = await _context.DomainUsers
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        userNames.TryGetValue(inst.EvaluatorUserId, out var evaluatorName);
        string? reviewerName = null;
        if (inst.ReviewedByUserId.HasValue && userNames.TryGetValue(inst.ReviewedByUserId.Value, out var rName))
        {
            reviewerName = rName;
        }

        var criteria = version?.Criteria?.ToList()
            ?? await _context.TemplateCriteria.Where(c => c.TemplateVersionId == inst.TemplateVersionId).ToListAsync(ct);

        var responseMap = (inst.Responses ?? new List<AssessmentResponse>())
            .GroupBy(r => r.CriterionId)
            .ToDictionary(g => g.Key, g => g.Last());

        var criteriaTree = TaskCriterionTreeMapper.BuildCriteriaTree(criteria, responseMap);

        var eligibility = ReviewEligibilityHelper.Evaluate(inst, _tenantContext);
        bool isSelfEvaluation = eligibility.IsSelfEvaluation;
        bool canApproveOrReturn = eligibility.CanApprove;
        string? cannotReviewReason = eligibility.CannotReviewReason;

        var historyDtos = (inst.ApprovalHistory ?? new List<AssessmentApprovalHistory>())
            .OrderBy(h => h.DecidedAtUtc)
            .Select(MapHistoryToDto)
            .ToList();

        return new ReviewDetailDto
        {
            AssessmentInstanceId = inst.Id,
            TaskOccurrenceId = inst.TaskOccurrenceId,
            TaskCode = $"T-{inst.TaskOccurrenceId.ToString()[..4].ToUpper()}",
            TaskTitle = occ?.Title ?? "Assessment",
            TemplateName = template?.Name ?? "Observation Rubric",
            TemplateCode = template?.Code ?? "TMP-101",
            TemplateVersionNumber = version?.VersionNumber,
            TargetId = inst.TargetId,
            TargetType = inst.TargetType.ToString(),
            TargetDisplayName = inst.TargetDisplayName,
            GradeName = occ?.GradeName ?? string.Empty,
            SectionName = sectionName,
            SubjectName = occ?.SubjectName ?? string.Empty,
            SchoolName = schoolName,
            BranchName = branchName,
            EvaluatorUserId = inst.EvaluatorUserId,
            EvaluatorName = evaluatorName ?? "Coordinator",
            Status = inst.Status.ToString(),
            ScheduledDate = occ?.ScheduledDate,
            DueDate = occ?.DueDate,
            SubmittedAtUtc = inst.SubmittedAtUtc,
            ReviewedAtUtc = inst.ReviewedAtUtc,
            ApprovedAtUtc = inst.ApprovedAtUtc,
            ReviewedByName = reviewerName,
            RawScoreEarned = inst.RawScoreEarned,
            MaxScorePossible = inst.MaxScorePossible,
            NormalizedPercentage = inst.NormalizedPercentage,
            EvaluatorRemarks = inst.EvaluatorRemarks,
            ReviewRemarks = inst.ReviewRemarks,
            ReturnReason = inst.ReturnReason,
            IsSelfEvaluation = isSelfEvaluation,
            CanApproveOrReturn = canApproveOrReturn,
            CannotReviewReason = cannotReviewReason,
            ApprovalPolicySnapshot = inst.ApprovalPolicySnapshot.ToString(),
            RequiredApprovalTiers = inst.RequiredApprovalTiers,
            CurrentApprovalTier = inst.CurrentApprovalTier,
            ApprovalStatusLabel = GetApprovalStatusLabel(inst),
            CriteriaTree = criteriaTree,
            ApprovalHistory = historyDtos
        };
    }

    public async Task<AssessmentInstanceDto> ApproveAssessmentAsync(
        Guid instanceId,
        ApproveAssessmentRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        EnsureSupervisoryAuthority(inst, "approve");

        if (inst.Status != AssessmentStatus.Submitted && inst.Status != AssessmentStatus.UnderReview)
            throw new InvalidOperationException($"Only assessments with status 'Submitted' or 'UnderReview' can be approved. Current status: '{inst.Status}'.");

        if (!CanActOnCurrentTier(inst, out var tierDeniedReason))
            throw new UnauthorizedAccessException(tierDeniedReason ?? "You are not authorized to approve this assessment at its current approval tier.");

        var reviewer = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Email == userEmail, ct);
        Guid reviewerId = reviewer?.Id ?? _tenantContext.UserId ?? Guid.Empty;

        // No Self-Approval Rule: Reviewer cannot be the evaluator (applies to ALL roles including PlatformAdmin)
        if (reviewerId != Guid.Empty && inst.EvaluatorUserId == reviewerId)
        {
            throw new InvalidOperationException("Self-approval is prohibited. An evaluator cannot review and approve their own assessment.");
        }

        // Separation of Duties: In Two-Tier mode, Tier 2 approver cannot be the same user who approved Tier 1 in this cycle
        if (IsSameTier1ApproverInCurrentCycle(inst, reviewerId))
        {
            throw new UnauthorizedAccessException("Separation of duties: the Tier 1 reviewer cannot also perform the Tier 2 final approval.");
        }

        var prevStatus = inst.Status;
        var prevTier = inst.CurrentApprovalTier <= 0 ? 1 : inst.CurrentApprovalTier;
        var now = DateTime.UtcNow;
        var reviewerName = reviewer?.FullName ?? userEmail;
        var reviewerRole = ResolveReviewerRoleName(inst);

        bool isTwoTierStep1 = inst.RequiredApprovalTiers == 2 && prevTier == 1;
        if (isTwoTierStep1)
        {
            // Tier 1 approval advances to Tier 2 (Principal) without finalizing
            inst.Status = AssessmentStatus.UnderReview;
            inst.CurrentApprovalTier = 2;
            inst.ReviewRemarks = request.Remarks;
            inst.ReviewedByUserId = reviewerId;
            inst.ReviewedAtUtc = now;
        }
        else
        {
            // Single-Tier OR Tier 2 final approval
            inst.Status = AssessmentStatus.Approved;
            inst.ApprovedAtUtc = now;
            inst.ApprovedByUserId = reviewerId;
            inst.ReviewRemarks = request.Remarks;
            inst.ReviewedByUserId = reviewerId;
            inst.ReviewedAtUtc = now;

            // Phase 6.2: Evaluate school observation release policy at final approval
            var school = await _context.Schools.IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == inst.SchoolId, ct);
            var releaseMode = school?.ObservationReleaseMode ?? ObservationReleaseMode.AutoOnApproval;
            inst.ReleasePolicySnapshot = releaseMode;

            if (inst.TargetType == AssessmentTargetType.Teacher && releaseMode == ObservationReleaseMode.AutoOnApproval)
            {
                inst.IsReleased = true;
                inst.ReleasedAtUtc = now;
                inst.ReleasedByUserId = reviewerId;
            }
            else if (inst.TargetType == AssessmentTargetType.Teacher)
            {
                inst.IsReleased = false;
                inst.ReleasedAtUtc = null;
                inst.ReleasedByUserId = null;
            }
        }

        var historyEntry = new AssessmentApprovalHistory
        {
            TenantId = inst.TenantId,
            AssessmentInstanceId = inst.Id,
            ApprovalTier = prevTier,
            ReviewerUserId = reviewerId,
            ReviewerName = reviewerName,
            ReviewerRole = reviewerRole,
            Decision = ApprovalDecision.Approved,
            Remarks = request.Remarks,
            PreviousStatus = prevStatus,
            NextStatus = inst.Status,
            PreviousTier = prevTier,
            NextTier = inst.CurrentApprovalTier,
            DecidedAtUtc = now
        };
        _context.AssessmentApprovalHistories.Add(historyEntry);

        // Check parent TaskOccurrence
        if (inst.TaskOccurrence != null)
        {
            var siblings = await _context.AssessmentInstances
                .Where(a => a.TaskOccurrenceId == inst.TaskOccurrenceId)
                .ToListAsync(ct);

            bool allApproved = siblings.All(s => s.Id == inst.Id ? inst.Status == AssessmentStatus.Approved : s.Status == AssessmentStatus.Approved);
            if (allApproved)
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Approved;
                inst.TaskOccurrence.ApprovedAtUtc = now;
                inst.TaskOccurrence.ApprovedByUserId = reviewerId;
            }
            else if (siblings.Any(s => s.Id != inst.Id && s.Status == AssessmentStatus.Returned))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Returned;
            }
            else if (siblings.Any(s => s.Id == inst.Id ? inst.Status == AssessmentStatus.UnderReview : s.Status == AssessmentStatus.UnderReview))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.UnderReview;
            }
            else if (siblings.All(s => s.Id == inst.Id ? (inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.Approved) : (s.Status == AssessmentStatus.Submitted || s.Status == AssessmentStatus.Approved)))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Submitted;
            }
            else
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.InProgress;
            }
        }

        if (_notificationDispatcher != null)
        {
            var taskTitle = inst.TaskOccurrence?.Title ?? "assessment";
            if (isTwoTierStep1)
            {
                var tier2Reviewers = (await NotificationRecipientResolver.ResolveEligibleReviewersAsync(_context, inst, ct))
                    .Where(id => id != reviewerId)
                    .ToList();

                if (tier2Reviewers.Count > 0)
                {
                    await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
                    {
                        TenantId = inst.TenantId,
                        SchoolId = inst.SchoolId,
                        BranchId = inst.BranchId,
                        RecipientUserIds = tier2Reviewers,
                        Type = NotificationType.ReviewAwaitingAction,
                        Title = "Assessment waiting for final approval",
                        Message = $"{inst.TargetDisplayName}'s {taskTitle} has passed initial review and is waiting for your final approval.",
                        RelatedEntityType = "AssessmentInstance",
                        RelatedEntityId = inst.Id,
                        DestinationUrl = $"/reviews?instanceId={inst.Id}",
                        EventKeyPrefix = $"review-tier2:{inst.Id:N}:{now:yyyyMMddHHmmss}"
                    }, ct);
                }
            }
            else
            {
                if (inst.EvaluatorUserId != Guid.Empty && inst.EvaluatorUserId != reviewerId)
                {
                    await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
                    {
                        TenantId = inst.TenantId,
                        SchoolId = inst.SchoolId,
                        BranchId = inst.BranchId,
                        RecipientUserIds = new[] { inst.EvaluatorUserId },
                        Type = NotificationType.AssessmentApproved,
                        Title = "Assessment approved",
                        Message = $"{inst.TargetDisplayName}'s {taskTitle} has been approved.",
                        RelatedEntityType = "AssessmentInstance",
                        RelatedEntityId = inst.Id,
                        DestinationUrl = $"/tasks/{inst.TaskOccurrenceId}?instanceId={inst.Id}",
                        EventKeyPrefix = $"assessment-approved:{inst.Id:N}:{now:yyyyMMddHHmmss}"
                    }, ct);
                }

                if (inst.TargetType == AssessmentTargetType.Teacher && inst.IsReleased && inst.TargetId != Guid.Empty)
                {
                    await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
                    {
                        TenantId = inst.TenantId,
                        SchoolId = inst.SchoolId,
                        BranchId = inst.BranchId,
                        RecipientUserIds = new[] { inst.TargetId },
                        Type = NotificationType.ObservationReleased,
                        Title = "Your observation feedback is ready",
                        Message = $"Your {taskTitle} feedback has been released for your review.",
                        RelatedEntityType = "AssessmentInstance",
                        RelatedEntityId = inst.Id,
                        DestinationUrl = $"/observations/{inst.Id}",
                        EventKeyPrefix = $"obs-released:{inst.Id:N}"
                    }, ct);
                }
            }
        }

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = inst.TenantId,
            SchoolId = inst.SchoolId,
            BranchId = inst.BranchId,
            Action = isTwoTierStep1 ? "Assessment.Tier1Approved" : "Assessment.Approved",
            Category = "Assessment",
            EntityType = nameof(AssessmentInstance),
            EntityId = inst.Id.ToString(),
            Summary = isTwoTierStep1
                ? $"Completed Tier 1 review for {inst.TargetDisplayName} ({inst.TaskOccurrence?.Title ?? "Assessment"}) and forwarded for final approval."
                : $"Approved assessment for {inst.TargetDisplayName} ({inst.TaskOccurrence?.Title ?? "Assessment"}).",
            NewValues = new
            {
                Status = inst.Status.ToString(),
                ApprovalTier = isTwoTierStep1 ? 1 : inst.RequiredApprovalTiers,
                NormalizedPercentage = inst.NormalizedPercentage
            }
        });

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("This assessment was already reviewed or modified by another user. Please refresh and try again.");
        }

        return await MapToInstanceDtoAsync(inst, reviewer?.FullName, ct);
    }

    public async Task<AssessmentInstanceDto> ReturnAssessmentAsync(
        Guid instanceId,
        ReturnAssessmentRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.ReturnReason))
        {
            throw new InvalidOperationException("A return reason explaining required corrections is mandatory when returning an assessment.");
        }

        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.Responses)
            .Include(a => a.ApprovalHistory)
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        EnsureSupervisoryAuthority(inst, "return");

        if (inst.Status != AssessmentStatus.Submitted && inst.Status != AssessmentStatus.UnderReview)
            throw new InvalidOperationException($"Only assessments with status 'Submitted' or 'UnderReview' can be returned. Current status: '{inst.Status}'.");

        if (!CanActOnCurrentTier(inst, out var tierDeniedReason))
            throw new UnauthorizedAccessException(tierDeniedReason ?? "You are not authorized to return this assessment at its current approval tier.");

        var reviewer = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Email == userEmail, ct);
        Guid reviewerId = reviewer?.Id ?? _tenantContext.UserId ?? Guid.Empty;

        // No Self-Review (applies to ALL roles including PlatformAdmin)
        if (reviewerId != Guid.Empty && inst.EvaluatorUserId == reviewerId)
        {
            throw new InvalidOperationException("Self-review is prohibited. An evaluator cannot return their own assessment.");
        }

        var prevStatus = inst.Status;
        var prevTier = inst.CurrentApprovalTier <= 0 ? 1 : inst.CurrentApprovalTier;
        var now = DateTime.UtcNow;
        var trimmedReason = request.ReturnReason.Trim();

        inst.Status = AssessmentStatus.Returned;
        inst.ReturnReason = trimmedReason;
        inst.ReviewedByUserId = reviewerId;
        inst.ReviewedAtUtc = now;
        inst.CurrentApprovalTier = 1; // Restart sequence at Tier 1 on resubmission

        var historyEntry = new AssessmentApprovalHistory
        {
            TenantId = inst.TenantId,
            AssessmentInstanceId = inst.Id,
            ApprovalTier = prevTier,
            ReviewerUserId = reviewerId,
            ReviewerName = reviewer?.FullName ?? userEmail,
            ReviewerRole = ResolveReviewerRoleName(inst),
            Decision = ApprovalDecision.Returned,
            Remarks = trimmedReason,
            PreviousStatus = prevStatus,
            NextStatus = AssessmentStatus.Returned,
            PreviousTier = prevTier,
            NextTier = 1,
            DecidedAtUtc = now
        };
        _context.AssessmentApprovalHistories.Add(historyEntry);

        if (inst.TaskOccurrence != null)
        {
            inst.TaskOccurrence.Status = TaskOccurrenceStatus.Returned;
            inst.TaskOccurrence.ReturnReason = trimmedReason;
        }

        if (_notificationDispatcher != null && inst.EvaluatorUserId != Guid.Empty)
        {
            var taskTitle = inst.TaskOccurrence?.Title ?? "assessment";
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = inst.TenantId,
                SchoolId = inst.SchoolId,
                BranchId = inst.BranchId,
                RecipientUserIds = new[] { inst.EvaluatorUserId },
                Type = NotificationType.AssessmentReturned,
                Title = "Assessment returned for correction",
                Message = $"{inst.TargetDisplayName}'s {taskTitle} has been returned for correction.",
                RelatedEntityType = "AssessmentInstance",
                RelatedEntityId = inst.Id,
                DestinationUrl = $"/tasks/{inst.TaskOccurrenceId}?instanceId={inst.Id}",
                EventKeyPrefix = $"assessment-returned:{inst.Id:N}:{now:yyyyMMddHHmmss}"
            }, ct);
        }

        _auditService?.Stage(new AuditEntryRequest
        {
            TenantId = inst.TenantId,
            SchoolId = inst.SchoolId,
            BranchId = inst.BranchId,
            Action = "Assessment.Returned",
            Category = "Assessment",
            EntityType = nameof(AssessmentInstance),
            EntityId = inst.Id.ToString(),
            Summary = $"Returned assessment for {inst.TargetDisplayName} ({inst.TaskOccurrence?.Title ?? "Assessment"}) for correction.",
            NewValues = new
            {
                Status = nameof(AssessmentStatus.Returned),
                ReturnReason = trimmedReason
            }
        });

        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("This assessment was already reviewed or modified by another user. Please refresh and try again.");
        }

        return await MapToInstanceDtoAsync(inst, reviewer?.FullName, ct);
    }

    private void EnsureSupervisoryAuthority(AssessmentInstance inst, string actionVerb)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != Guid.Empty && inst.TenantId != _tenantContext.TenantId)
            throw new System.Security.SecurityException("Cross-tenant assessment review operation rejected.");

        if (!ReviewEligibilityHelper.HasSupervisoryAuthority(inst, _tenantContext))
        {
            throw new UnauthorizedAccessException($"Unauthorized: You do not have supervisory authority to {actionVerb} assessments.");
        }
    }

    private bool CanActOnCurrentTier(AssessmentInstance inst, out string? deniedReason)
        => ReviewEligibilityHelper.CanActOnCurrentTier(inst, _tenantContext, out deniedReason);

    private static bool IsSameTier1ApproverInCurrentCycle(AssessmentInstance inst, Guid reviewerId)
        => ReviewEligibilityHelper.IsSameTier1ApproverInCurrentCycle(inst, reviewerId);

    private string ResolveReviewerRoleName(AssessmentInstance inst)
    {
        if (inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 1)
        {
            if (_tenantContext.HasRole(SystemRole.SeniorCoordinator)) return nameof(SystemRole.SeniorCoordinator);
            if (_tenantContext.HasRole(SystemRole.HOD)) return nameof(SystemRole.HOD);
        }
        if (_tenantContext.HasRole(SystemRole.Principal)) return nameof(SystemRole.Principal);
        if (_tenantContext.HasRole(SystemRole.AcademicHead)) return nameof(SystemRole.AcademicHead);
        if (_tenantContext.HasRole(SystemRole.SeniorCoordinator)) return nameof(SystemRole.SeniorCoordinator);
        if (_tenantContext.HasRole(SystemRole.HOD)) return nameof(SystemRole.HOD);
        if (_tenantContext.HasRole(SystemRole.SchoolAdmin)) return nameof(SystemRole.SchoolAdmin);
        if (_tenantContext.HasRole(SystemRole.Owner)) return nameof(SystemRole.Owner);
        if (_tenantContext.IsPlatformAdmin) return nameof(SystemRole.PlatformAdmin);
        return "Supervisor";
    }

    private static string GetApprovalStatusLabel(AssessmentInstance inst)
        => GetApprovalStatusLabel(inst.Status, inst.RequiredApprovalTiers, inst.CurrentApprovalTier);

    private static string GetApprovalStatusLabel(AssessmentStatus status, int requiredApprovalTiers, int currentApprovalTier) => status switch
    {
        AssessmentStatus.Approved => "Approved",
        AssessmentStatus.Returned => "Returned for Correction",
        AssessmentStatus.Draft => "Draft",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when requiredApprovalTiers == 2 && currentApprovalTier == 1 => "Awaiting Tier 1 Review",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when requiredApprovalTiers == 2 && currentApprovalTier == 2 => "Awaiting Principal Approval",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview => "Awaiting Review",
        _ => status.ToString()
    };

    private static AssessmentApprovalHistoryDto MapHistoryToDto(AssessmentApprovalHistory h) => new()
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
    };

    private async Task<AssessmentInstanceDto> MapToInstanceDtoAsync(AssessmentInstance inst, string? reviewerName, CancellationToken ct)
    {
        string evaluatorName = string.Empty;
        var user = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Id == inst.EvaluatorUserId, ct);
        if (user != null) evaluatorName = user.FullName;

        var criteria = inst.TemplateVersion?.Criteria ?? new List<TemplateCriterion>();
        var respDtos = new List<AssessmentResponseDto>();

        if (inst.Responses != null)
        {
            foreach (var r in inst.Responses)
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
        return new AssessmentInstanceDto
        {
            Id = inst.Id,
            TaskOccurrenceId = inst.TaskOccurrenceId,
            TemplateVersionId = inst.TemplateVersionId,
            TargetId = inst.TargetId,
            TargetType = inst.TargetType.ToString(),
            TargetDisplayName = inst.TargetDisplayName,
            EvaluatorUserId = inst.EvaluatorUserId,
            EvaluatorName = evaluatorName,
            Status = inst.Status.ToString(),
            RawScoreEarned = inst.RawScoreEarned,
            MaxScorePossible = inst.MaxScorePossible,
            NormalizedPercentage = inst.NormalizedPercentage,
            EvaluatorRemarks = inst.EvaluatorRemarks,
            SubmittedAtUtc = inst.SubmittedAtUtc,
            ApprovedAtUtc = inst.ApprovedAtUtc,
            ApprovedByUserId = inst.ApprovedByUserId,
            ReviewRemarks = inst.ReviewRemarks,
            ReturnReason = inst.ReturnReason,
            ReviewedByUserId = inst.ReviewedByUserId,
            ReviewedByName = reviewerName,
            ReviewedAtUtc = inst.ReviewedAtUtc,
            ApprovalPolicySnapshot = inst.ApprovalPolicySnapshot.ToString(),
            RequiredApprovalTiers = inst.RequiredApprovalTiers,
            CurrentApprovalTier = inst.CurrentApprovalTier,
            ApprovalStatusLabel = eligibility.ApprovalStatusLabel,
            CanApprove = eligibility.CanApprove,
            CanReturn = eligibility.CanReturn,
            CannotReviewReason = eligibility.CannotReviewReason,
            Responses = respDtos,
            ApprovalHistory = (inst.ApprovalHistory ?? new List<AssessmentApprovalHistory>())
                .OrderBy(h => h.DecidedAtUtc)
                .Select(MapHistoryToDto)
                .ToList()
        };
    }
}
