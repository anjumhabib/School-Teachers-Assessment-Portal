using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Tasks;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class AssessmentReviewService : IAssessmentReviewService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly ILogger<AssessmentReviewService> _logger;

    public AssessmentReviewService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        ILogger<AssessmentReviewService> logger)
    {
        _context = context;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    public async Task<List<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter filter, CancellationToken ct = default)
    {
        var query = _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
                .ThenInclude(t => t!.TemplateVersion)
                    .ThenInclude(v => v!.Template)
            .Where(a => a.Status == AssessmentStatus.Submitted || a.Status == AssessmentStatus.UnderReview)
            .AsQueryable();

        // Enforce role-based supervisory scoping
        if (!_tenantContext.IsPlatformAdmin && !_tenantContext.HasRole(SystemRole.Owner))
        {
            if (_tenantContext.HasRole(SystemRole.Principal) && _tenantContext.SchoolId.HasValue)
            {
                query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
            }
            else if (_tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD) || _tenantContext.HasRole(SystemRole.SchoolAdmin))
            {
                if (_tenantContext.ActiveBranchId.HasValue)
                {
                    query = query.Where(a => a.BranchId == _tenantContext.ActiveBranchId.Value);
                }
            }
            else
            {
                // Regular teachers or coordinators without supervisory rights see nothing in the review queue
                return new List<PendingReviewDto>();
            }
        }

        if (filter.BranchId.HasValue)
            query = query.Where(a => a.BranchId == filter.BranchId.Value);

        if (!string.IsNullOrEmpty(filter.TargetType) && Enum.TryParse<AssessmentTargetType>(filter.TargetType, true, out var tt))
            query = query.Where(a => a.TargetType == tt);

        var list = await query.OrderByDescending(a => a.SubmittedAtUtc).ToListAsync(ct);

        var schoolIds = list.Select(a => a.SchoolId).Distinct().ToList();
        var branchIds = list.Select(a => a.BranchId).Distinct().ToList();
        var evaluatorIds = list.Select(a => a.EvaluatorUserId).Distinct().ToList();
        var sectionIds = list.Where(a => a.ClassSectionId.HasValue).Select(a => a.ClassSectionId!.Value)
            .Union(list.Where(a => a.TaskOccurrence?.ClassSectionId != null).Select(a => a.TaskOccurrence!.ClassSectionId!.Value))
            .Distinct().ToList();

        var schools = await _context.Schools.IgnoreQueryFilters()
            .Where(s => schoolIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Name, ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .Where(b => branchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, b => b.Name, ct);

        var users = await _context.DomainUsers
            .Where(u => evaluatorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        var sections = sectionIds.Count > 0
            ? await _context.ClassSections.IgnoreQueryFilters()
                .Where(s => sectionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.SectionName, ct)
            : new Dictionary<Guid, string>();

        var dtos = new List<PendingReviewDto>();
        for (int i = 0; i < list.Count; i++)
        {
            var inst = list[i];
            schools.TryGetValue(inst.SchoolId, out var sName);
            branches.TryGetValue(inst.BranchId, out var bName);
            users.TryGetValue(inst.EvaluatorUserId, out var evalName);

            var occ = inst.TaskOccurrence;
            var template = occ?.TemplateVersion?.Template;

            string secName = string.Empty;
            if (inst.ClassSectionId.HasValue && sections.TryGetValue(inst.ClassSectionId.Value, out var s1))
            {
                secName = s1;
            }
            else if (occ?.ClassSectionId.HasValue == true && sections.TryGetValue(occ.ClassSectionId.Value, out var s2))
            {
                secName = s2;
            }

            var taskCode = $"T-{inst.TaskOccurrenceId.ToString()[..4].ToUpper()}";

            dtos.Add(new PendingReviewDto
            {
                AssessmentInstanceId = inst.Id,
                TaskOccurrenceId = inst.TaskOccurrenceId,
                TaskCode = taskCode,
                TaskTitle = occ?.Title ?? "Assessment",
                TemplateName = template?.Name ?? "Observation Rubric",
                TemplateCode = template?.Code ?? "TMP-101",
                EvaluatorName = evalName ?? "Coordinator",
                TargetName = inst.TargetDisplayName,
                TargetType = inst.TargetType.ToString(),
                GradeName = occ?.GradeName ?? string.Empty,
                SectionName = secName,
                SubjectName = occ?.SubjectName ?? string.Empty,
                NormalizedPercentage = inst.NormalizedPercentage,
                SubmittedAtUtc = inst.SubmittedAtUtc,
                EvaluatorRemarks = inst.EvaluatorRemarks,
                Status = inst.Status.ToString(),
                SchoolName = sName ?? "School",
                BranchName = bName ?? "Branch"
            });
        }

        return dtos;
    }

    public async Task<ReviewDetailDto?> GetReviewDetailAsync(Guid instanceId, CancellationToken ct = default)
    {
        var inst = await _context.AssessmentInstances
            .Include(a => a.TaskOccurrence)
            .Include(a => a.Responses)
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

        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        bool isSelfEvaluation = currentUserId != Guid.Empty && inst.EvaluatorUserId == currentUserId && !_tenantContext.IsPlatformAdmin;
        bool isPendingStatus = inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.UnderReview;
        bool canApproveOrReturn = isPendingStatus && !isSelfEvaluation;

        string? cannotReviewReason = null;
        if (isSelfEvaluation)
        {
            cannotReviewReason = "Self-approval and self-return are prohibited. Another authorized supervisor must review this assessment.";
        }
        else if (!isPendingStatus)
        {
            cannotReviewReason = $"This assessment has status '{inst.Status}' and is not currently awaiting supervisory review.";
        }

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
            CriteriaTree = criteriaTree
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
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        EnsureSupervisoryAuthority(inst, "approve");

        if (inst.Status != AssessmentStatus.Submitted && inst.Status != AssessmentStatus.UnderReview)
            throw new InvalidOperationException($"Only assessments with status 'Submitted' or 'UnderReview' can be approved. Current status: '{inst.Status}'.");

        var reviewer = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Email == userEmail, ct);
        Guid reviewerId = reviewer?.Id ?? _tenantContext.UserId ?? Guid.Empty;

        // No Self-Approval Rule: Reviewer cannot be the evaluator
        if (reviewerId != Guid.Empty && inst.EvaluatorUserId == reviewerId && !_tenantContext.IsPlatformAdmin)
        {
            throw new InvalidOperationException("Self-approval is prohibited. An evaluator cannot review and approve their own assessment.");
        }

        inst.Status = AssessmentStatus.Approved;
        inst.ApprovedAtUtc = DateTime.UtcNow;
        inst.ApprovedByUserId = reviewerId;
        inst.ReviewRemarks = request.Remarks;
        inst.ReviewedByUserId = reviewerId;
        inst.ReviewedAtUtc = DateTime.UtcNow;

        // Check parent TaskOccurrence
        if (inst.TaskOccurrence != null)
        {
            var siblings = await _context.AssessmentInstances
                .Where(a => a.TaskOccurrenceId == inst.TaskOccurrenceId)
                .ToListAsync(ct);

            bool allApproved = siblings.All(s => s.Id == inst.Id || s.Status == AssessmentStatus.Approved);
            if (allApproved)
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Approved;
                inst.TaskOccurrence.ApprovedAtUtc = DateTime.UtcNow;
                inst.TaskOccurrence.ApprovedByUserId = reviewerId;
            }
            else if (siblings.Any(s => s.Id != inst.Id && s.Status == AssessmentStatus.Returned))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Returned;
            }
            else if (siblings.All(s => s.Id == inst.Id || s.Status == AssessmentStatus.Submitted || s.Status == AssessmentStatus.Approved))
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.Submitted;
            }
            else
            {
                inst.TaskOccurrence.Status = TaskOccurrenceStatus.InProgress;
            }
        }

        await _context.SaveChangesAsync(ct);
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
            .Include(a => a.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(a => a.Id == instanceId, ct);

        if (inst == null)
            throw new KeyNotFoundException($"Assessment instance '{instanceId}' was not found.");

        EnsureSupervisoryAuthority(inst, "return");

        if (inst.Status != AssessmentStatus.Submitted && inst.Status != AssessmentStatus.UnderReview)
            throw new InvalidOperationException($"Only assessments with status 'Submitted' or 'UnderReview' can be returned. Current status: '{inst.Status}'.");

        var reviewer = await _context.DomainUsers.FirstOrDefaultAsync(u => u.Email == userEmail, ct);
        Guid reviewerId = reviewer?.Id ?? _tenantContext.UserId ?? Guid.Empty;

        // No Self-Review
        if (reviewerId != Guid.Empty && inst.EvaluatorUserId == reviewerId && !_tenantContext.IsPlatformAdmin)
        {
            throw new InvalidOperationException("Self-review is prohibited. An evaluator cannot return their own assessment.");
        }

        inst.Status = AssessmentStatus.Returned;
        inst.ReturnReason = request.ReturnReason.Trim();
        inst.ReviewedByUserId = reviewerId;
        inst.ReviewedAtUtc = DateTime.UtcNow;

        if (inst.TaskOccurrence != null)
        {
            inst.TaskOccurrence.Status = TaskOccurrenceStatus.Returned;
            inst.TaskOccurrence.ReturnReason = request.ReturnReason.Trim();
        }

        await _context.SaveChangesAsync(ct);
        return await MapToInstanceDtoAsync(inst, reviewer?.FullName, ct);
    }

    private void EnsureSupervisoryAuthority(AssessmentInstance inst, string actionVerb)
    {
        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != Guid.Empty && inst.TenantId != _tenantContext.TenantId)
            throw new System.Security.SecurityException("Cross-tenant assessment review operation rejected.");

        bool hasSupervisoryRole = _tenantContext.IsPlatformAdmin ||
            _tenantContext.HasRole(SystemRole.Owner) ||
            (_tenantContext.HasRole(SystemRole.Principal) && (!_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == inst.SchoolId)) ||
            ((_tenantContext.HasRole(SystemRole.SeniorCoordinator) || _tenantContext.HasRole(SystemRole.HOD) || _tenantContext.HasRole(SystemRole.SchoolAdmin)) &&
             (!_tenantContext.ActiveBranchId.HasValue || _tenantContext.ActiveBranchId.Value == inst.BranchId));

        if (!hasSupervisoryRole)
        {
            throw new UnauthorizedAccessException($"Unauthorized: You do not have supervisory authority to {actionVerb} assessments.");
        }
    }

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
            Responses = respDtos
        };
    }
}
