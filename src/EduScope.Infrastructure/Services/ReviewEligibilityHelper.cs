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
    public static bool IsObservedTeacherSelf(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        return inst.TargetType == AssessmentTargetType.Teacher &&
               tenantContext.UserId.HasValue &&
               tenantContext.UserId.Value != Guid.Empty &&
               inst.TargetId == tenantContext.UserId.Value;
    }

    public static bool HasSupervisoryAuthority(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        if (!tenantContext.UserId.HasValue || tenantContext.UserId.Value == Guid.Empty)
            return false;

        // Self-target confidentiality: being the observed teacher takes precedence over any supervisory role
        if (IsObservedTeacherSelf(inst, tenantContext))
            return false;

        // Fail-closed tenant isolation: PlatformAdmin also requires an explicit non-empty support tenant context
        if (tenantContext.TenantId == Guid.Empty || inst.TenantId != tenantContext.TenantId)
            return false;

        if (tenantContext.IsPlatformAdmin)
            return true;

        if (tenantContext.HasRole(SystemRole.Owner))
            return !tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId;

        if (tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead))
        {
            if (tenantContext.SchoolId.HasValue && tenantContext.SchoolId.Value == inst.SchoolId)
                return true;
        }

        if (tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
            tenantContext.HasRole(SystemRole.HOD) ||
            tenantContext.HasRole(SystemRole.SchoolAdmin))
        {
            if (tenantContext.ActiveBranchId.HasValue &&
                tenantContext.ActiveBranchId.Value == inst.BranchId &&
                (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Single record-level read authorization policy for AssessmentInstance across list, detail, task, and print paths.
    /// </summary>
    public static bool CanReadAssessmentInstance(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        if (!tenantContext.UserId.HasValue || tenantContext.UserId.Value == Guid.Empty)
            return false;

        if (tenantContext.TenantId == Guid.Empty || inst.TenantId != tenantContext.TenantId)
            return false;

        // Observed teacher self-access: release gate applies regardless of any additional roles
        if (IsObservedTeacherSelf(inst, tenantContext))
            return inst.Status == AssessmentStatus.Approved && inst.IsReleased;

        if (HasSupervisoryAuthority(inst, tenantContext))
            return true;

        var uid = tenantContext.UserId.Value;
        bool isAssignedEvaluator = inst.EvaluatorUserId == uid ||
                                   (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == uid);
        if (isAssignedEvaluator)
        {
            // Enforce current school and branch scope: being the original evaluator/assignee
            // must not grant access after transfer to another school or branch.
            bool sameSchool = tenantContext.SchoolId.HasValue && inst.SchoolId == tenantContext.SchoolId.Value;
            bool isSchoolWideRole = tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead);
            bool sameBranch = tenantContext.ActiveBranchId.HasValue && inst.BranchId == tenantContext.ActiveBranchId.Value;

            if (sameSchool && (isSchoolWideRole || sameBranch))
                return true;
        }

        // Plain Coordinator (non-supervisory) may read branch-scoped student assessments, never other teachers' observations
        if (tenantContext.HasRole(SystemRole.Coordinator) &&
            inst.TargetType != AssessmentTargetType.Teacher &&
            tenantContext.ActiveBranchId.HasValue &&
            inst.BranchId == tenantContext.ActiveBranchId.Value &&
            (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether the current user may view internal supervisory approval history
    /// (tier decisions, intermediate reviewer names/remarks, and prior return reasons).
    /// Observed teachers viewing their own teacher observations must never receive supervisor-only
    /// internal approval history regardless of additional supervisory or evaluator roles.
    /// </summary>
    public static bool CanViewInternalApprovalHistory(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        if (!CanReadAssessmentInstance(inst, tenantContext))
            return false;

        if (inst.TargetType != AssessmentTargetType.Teacher)
            return true;

        if (IsObservedTeacherSelf(inst, tenantContext))
            return false;

        if (HasSupervisoryAuthority(inst, tenantContext))
            return true;

        var uid = tenantContext.UserId!.Value;
        return inst.EvaluatorUserId == uid ||
               (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == uid);
    }

    /// <summary>
    /// Determines whether actionable return-for-correction feedback (ReturnReason, ReturnedByName/Role)
    /// may be shown on an AssessmentInstance. Allowed for internal-history viewers or for the assigned
    /// non-target evaluator while the instance is currently in Returned status.
    /// </summary>
    public static bool CanViewActionableReturnFeedback(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        if (CanViewInternalApprovalHistory(inst, tenantContext))
            return true;

        if (IsObservedTeacherSelf(inst, tenantContext))
            return false;

        return tenantContext.UserId.HasValue &&
               tenantContext.UserId.Value != Guid.Empty &&
               inst.Status == AssessmentStatus.Returned &&
               (inst.EvaluatorUserId == tenantContext.UserId.Value ||
                (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == tenantContext.UserId.Value));
    }

    public static bool CanReleaseObservation(AssessmentInstance inst, ICurrentTenantContext tenantContext)
    {
        // Self-target confidentiality & No Self-Release: observed teacher may NEVER release own observation
        if (IsObservedTeacherSelf(inst, tenantContext))
            return false;

        // Fail-closed tenant, school, and branch supervisory authority check
        if (!HasSupervisoryAuthority(inst, tenantContext))
            return false;

        // Administrative/oversight roles (Owner, PlatformAdmin, SchoolAdmin) and plain Coordinators
        // do NOT get observation release authority unless they also hold an explicit academic supervisor role
        // whose own school/branch scope matches this observation.
        bool hasPrincipalOrHead = (tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead)) &&
                                  tenantContext.SchoolId.HasValue &&
                                  tenantContext.SchoolId.Value == inst.SchoolId;
        bool hasBranchAcademicSupervisor = (tenantContext.HasRole(SystemRole.SeniorCoordinator) || tenantContext.HasRole(SystemRole.HOD)) &&
                                           tenantContext.ActiveBranchId.HasValue &&
                                           tenantContext.ActiveBranchId.Value == inst.BranchId &&
                                           (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId);

        return hasPrincipalOrHead || hasBranchAcademicSupervisor;
    }

    public static bool CanActOnCurrentTier(AssessmentInstance inst, ICurrentTenantContext tenantContext, out string? deniedReason)
    {
        deniedReason = null;

        bool hasPrincipalOrHead = (tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead)) &&
                                  tenantContext.SchoolId.HasValue &&
                                  tenantContext.SchoolId.Value == inst.SchoolId;
        bool hasTier1Academic = (tenantContext.HasRole(SystemRole.SeniorCoordinator) || tenantContext.HasRole(SystemRole.HOD)) &&
                                tenantContext.ActiveBranchId.HasValue &&
                                tenantContext.ActiveBranchId.Value == inst.BranchId &&
                                (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == inst.SchoolId);

        // Single-Tier: requires an explicit academic reviewer role (Owner/PlatformAdmin/SchoolAdmin alone are read-only oversight)
        if (inst.RequiredApprovalTiers <= 1)
        {
            if (hasPrincipalOrHead || hasTier1Academic)
                return true;

            deniedReason = "Read-only oversight: Only authorized academic reviewers (Principal, Academic Head, Senior Coordinator, or HOD) may approve or return assessments.";
            return false;
        }

        int tier = inst.CurrentApprovalTier <= 0 ? 1 : inst.CurrentApprovalTier;
        if (tier == 1)
        {
            if (!hasTier1Academic)
            {
                deniedReason = (hasPrincipalOrHead)
                    ? "This assessment is awaiting Tier 1 review by a Senior Coordinator or HOD."
                    : "Read-only oversight: Tier 1 review is restricted to an authorized Senior Coordinator or HOD.";
                return false;
            }
            return true;
        }

        if (tier == 2)
        {
            if (!hasPrincipalOrHead)
            {
                deniedReason = (hasTier1Academic)
                    ? "This assessment is awaiting Tier 2 final approval by the Principal or Academic Head."
                    : "Read-only oversight: Tier 2 final approval is restricted to an authorized Principal or Academic Head.";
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

    public static string FormatRoleDisplay(string? role) => role switch
    {
        nameof(SystemRole.SeniorCoordinator) => "Senior Coordinator",
        nameof(SystemRole.AcademicHead) => "Academic Head",
        nameof(SystemRole.SchoolAdmin) => "School Admin",
        nameof(SystemRole.PlatformAdmin) => "Platform Admin",
        _ => role ?? string.Empty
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
