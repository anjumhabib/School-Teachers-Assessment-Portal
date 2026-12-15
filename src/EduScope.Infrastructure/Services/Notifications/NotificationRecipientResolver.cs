using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services.Notifications;

internal static class NotificationRecipientResolver
{
    public static async Task<List<Guid>> ResolveEligibleReviewersAsync(
        EduScopeDbContext context,
        AssessmentInstance inst,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // Load active scope grants for this tenant & school
        var grants = await context.UserScopeGrants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(g => !g.IsDeleted &&
                        g.IsActive &&
                        g.TenantId == inst.TenantId &&
                        g.SchoolId == inst.SchoolId &&
                        (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= now) &&
                        (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= now))
            .Select(g => new { g.UserId, g.BranchId, g.Role })
            .ToListAsync(ct);

        IEnumerable<Guid> candidateIds;

        if (inst.RequiredApprovalTiers == 2)
        {
            int tier = inst.CurrentApprovalTier <= 0 ? 1 : inst.CurrentApprovalTier;
            if (tier == 1)
            {
                candidateIds = grants
                    .Where(g => g.BranchId == inst.BranchId &&
                                (g.Role == SystemRole.SeniorCoordinator || g.Role == SystemRole.HOD))
                    .Select(g => g.UserId);
            }
            else if (tier == 2)
            {
                candidateIds = grants
                    .Where(g => g.Role == SystemRole.Principal || g.Role == SystemRole.AcademicHead)
                    .Select(g => g.UserId);
            }
            else
            {
                candidateIds = Enumerable.Empty<Guid>();
            }
        }
        else
        {
            candidateIds = grants
                .Where(g => (g.Role == SystemRole.Principal || g.Role == SystemRole.AcademicHead) ||
                            (g.BranchId == inst.BranchId &&
                             (g.Role == SystemRole.SeniorCoordinator || g.Role == SystemRole.HOD)))
                .Select(g => g.UserId);
        }

        var excludedIds = new HashSet<Guid>();
        if (inst.EvaluatorUserId != Guid.Empty)
            excludedIds.Add(inst.EvaluatorUserId);

        if (inst.TargetType == AssessmentTargetType.Teacher && inst.TargetId != Guid.Empty)
            excludedIds.Add(inst.TargetId);

        // Separation of duties in Two-Tier mode: exclude Tier 1 approver from Tier 2
        if (inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 2)
        {
            var latestTier1ApproverId = await context.AssessmentApprovalHistories
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(h => h.AssessmentInstanceId == inst.Id &&
                            h.ApprovalTier == 1 &&
                            h.Decision == ApprovalDecision.Approved)
                .OrderByDescending(h => h.DecidedAtUtc)
                .Select(h => h.ReviewerUserId)
                .FirstOrDefaultAsync(ct);

            if (latestTier1ApproverId != Guid.Empty)
                excludedIds.Add(latestTier1ApproverId);
        }

        return candidateIds
            .Where(id => id != Guid.Empty && !excludedIds.Contains(id))
            .Distinct()
            .ToList();
    }

    public static async Task<List<Guid>> ResolveCorrectiveActionSupervisorsAsync(
        EduScopeDbContext context,
        CorrectiveAction action,
        Guid? excludeUserId = null,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var grants = await context.UserScopeGrants
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(g => !g.IsDeleted &&
                        g.IsActive &&
                        g.TenantId == action.TenantId &&
                        g.SchoolId == action.SchoolId &&
                        (!g.EffectiveFromUtc.HasValue || g.EffectiveFromUtc.Value <= now) &&
                        (!g.EffectiveToUtc.HasValue || g.EffectiveToUtc.Value >= now))
            .Select(g => new { g.UserId, g.BranchId, g.Role })
            .ToListAsync(ct);

        var recipients = grants
            .Where(g => (g.Role == SystemRole.Principal || g.Role == SystemRole.AcademicHead || g.Role == SystemRole.SchoolAdmin) ||
                        (g.BranchId == action.BranchId &&
                         (g.Role == SystemRole.SeniorCoordinator || g.Role == SystemRole.HOD)))
            .Select(g => g.UserId)
            .ToHashSet();

        if (action.CreatedByUserId != Guid.Empty)
            recipients.Add(action.CreatedByUserId);

        recipients.Remove(action.AssignedToUserId);
        if (excludeUserId.HasValue && excludeUserId.Value != Guid.Empty)
            recipients.Remove(excludeUserId.Value);

        return recipients.Where(id => id != Guid.Empty).ToList();
    }
}
