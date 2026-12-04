using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Enums;

namespace EduScope.Infrastructure.Services;

internal sealed record ReviewEligibilityResult(
    bool HasSupervisoryAuthority,
    bool IsSelfEvaluation,
    bool CanActOnTier,
    bool IsSameTier1Approver,
    bool CanApprove,
    bool CanReturn,
    string? CannotReviewReason,
    string ApprovalStatusLabel);

internal static class ReviewEligibilityHelper
{
    public static bool HasSupervisoryAuthority(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        if (!tenantContext.IsPlatformAdmin && tenantContext.TenantId != Guid.Empty && inst.TenantId != tenantContext.TenantId)
            return false;

        return tenantContext.IsPlatformAdmin ||
               tenantContext.HasRole(SystemRole.Owner) ||
               ((tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead)) &&
                (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId)) ||
               ((tenantContext.HasRole(SystemRole.SeniorCoordinator) || tenantContext.HasRole(SystemRole.HOD) || tenantContext.HasRole(SystemRole.SchoolAdmin)) &&
                (!tenantContext.ActiveBranchId.HasValue || tenantContext.ActiveBranchId.Value == inst.BranchId));
    }

    public static bool CanActOnCurrentTier(AssessmentInstance inst, ICurrentTenantContext tenantContext, out string? deniedReason)
    {
        deniedReason = null;
        if (inst.RequiredApprovalTiers <= 1)
            return true;

        int tier = inst.CurrentApprovalTier <= 0 ? 1 : inst.CurrentApprovalTier;
        if (tier == 1)
        {
            bool canTier1 = (tenantContext.HasRole(SystemRole.SeniorCoordinator) || tenantContext.HasRole(SystemRole.HOD)) &&
                            (tenantContext.IsPlatformAdmin || tenantContext.HasRole(SystemRole.Owner) || !tenantContext.ActiveBranchId.HasValue || tenantContext.ActiveBranchId.Value == inst.BranchId);
            if (!canTier1)
            {
                deniedReason = "This assessment is awaiting Tier 1 review by a Senior Coordinator or HOD.";
                return false;
            }
            return true;
        }

        if (tier == 2)
        {
            bool canTier2 = (tenantContext.IsPlatformAdmin || tenantContext.HasRole(SystemRole.Owner) ||
                             tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead)) &&
                            (tenantContext.IsPlatformAdmin || tenantContext.HasRole(SystemRole.Owner) || !tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId);
            if (!canTier2)
            {
                deniedReason = "This assessment is awaiting Tier 2 final approval by the Principal.";
                return false;
            }
            return true;
        }

        deniedReason = "Invalid approval tier state.";
        return false;
    }

    public static bool IsSameTier1ApproverInCurrentCycle(AssessmentInstance inst, Guid reviewerId)
    {
        if (reviewerId == Guid.Empty || inst.RequiredApprovalTiers != 2 || inst.CurrentApprovalTier != 2)
            return false;

        var history = inst.ApprovalHistory;
        if (history == null || history.Count == 0)
            return false;

        var latestTier1Approval = history
            .OrderByDescending(h => h.DecidedAtUtc)
            .TakeWhile(h => h.Decision != ApprovalDecision.Returned)
            .FirstOrDefault(h => h.ApprovalTier == 1 && h.Decision == ApprovalDecision.Approved);

        return latestTier1Approval != null && latestTier1Approval.ReviewerUserId == reviewerId;
    }

    public static string GetApprovalStatusLabel(AssessmentInstance inst) => inst.Status switch
    {
        AssessmentStatus.Approved => "Approved",
        AssessmentStatus.Returned => "Returned for Correction",
        AssessmentStatus.Draft => "Draft",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 1 => "Awaiting Tier 1 Review",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview when inst.RequiredApprovalTiers == 2 && inst.CurrentApprovalTier == 2 => "Awaiting Principal Approval",
        AssessmentStatus.Submitted or AssessmentStatus.UnderReview => "Awaiting Review",
        _ => inst.Status.ToString()
    };

    public static ReviewEligibilityResult Evaluate(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        bool hasSup = HasSupervisoryAuthority(inst, tenantContext);
        var currentUserId = tenantContext.UserId ?? Guid.Empty;
        bool isSelfEvaluation = currentUserId != Guid.Empty && inst.EvaluatorUserId == currentUserId;
        bool isPendingStatus = inst.Status == AssessmentStatus.Submitted || inst.Status == AssessmentStatus.UnderReview;
        bool canActOnTier = CanActOnCurrentTier(inst, tenantContext, out var tierDeniedReason);
        bool isSameTier1Approver = IsSameTier1ApproverInCurrentCycle(inst, currentUserId);

        bool canApprove = hasSup && isPendingStatus && !isSelfEvaluation && canActOnTier && !isSameTier1Approver;
        bool canReturn = hasSup && isPendingStatus && !isSelfEvaluation && canActOnTier;

        string? cannotReviewReason = null;
        if (!hasSup)
        {
            cannotReviewReason = "You do not have supervisory authority for this assessment.";
        }
        else if (isSelfEvaluation)
        {
            cannotReviewReason = "Self-approval and self-return are prohibited. Another authorized supervisor must review this assessment.";
        }
        else if (!isPendingStatus)
        {
            cannotReviewReason = $"This assessment has status '{inst.Status}' and is not currently awaiting supervisory review.";
        }
        else if (!canActOnTier)
        {
            cannotReviewReason = tierDeniedReason;
        }
        else if (isSameTier1Approver)
        {
            cannotReviewReason = "Separation of duties: the Tier 1 reviewer cannot also perform the Tier 2 final approval.";
        }

        return new ReviewEligibilityResult(
            hasSup,
            isSelfEvaluation,
            canActOnTier,
            isSameTier1Approver,
            canApprove,
            canReturn,
            cannotReviewReason,
            GetApprovalStatusLabel(inst));
    }
}
