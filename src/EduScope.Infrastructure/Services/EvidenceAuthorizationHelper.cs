using EduScope.Application.Common.Interfaces;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Entities.Storage;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

internal sealed record EvidenceAccessDecision(
    bool IsAllowed,
    string? ParentEntityType,
    Guid? ParentEntityId);

internal static class EvidenceAuthorizationHelper
{
    public static async Task<EvidenceAccessDecision> CanReadAttachmentAsync(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        FileAttachment attachment,
        CancellationToken ct = default)
    {
        if (!tenantContext.UserId.HasValue || tenantContext.UserId.Value == Guid.Empty)
            return new EvidenceAccessDecision(false, null, null);

        // Fail-closed tenant isolation (including PlatformAdmin requiring explicit support tenant context)
        if (tenantContext.TenantId == Guid.Empty || attachment.TenantId != tenantContext.TenantId)
            return new EvidenceAccessDecision(false, null, null);

        var uid = tenantContext.UserId.Value;

        // 1. Check AssessmentResponse parent(s)
        var assessmentInstanceIds = await context.AssessmentResponses
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.AttachmentFileId == attachment.Id)
            .Select(r => r.AssessmentInstanceId)
            .Distinct()
            .ToListAsync(ct);

        if (assessmentInstanceIds.Count > 0)
        {
            var instances = await context.AssessmentInstances
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(i => i.TaskOccurrence)
                .Where(i => assessmentInstanceIds.Contains(i.Id) && !i.IsDeleted)
                .ToListAsync(ct);

            foreach (var inst in instances)
            {
                if (ReviewEligibilityHelper.CanReadAssessmentInstance(inst, tenantContext))
                    return new EvidenceAccessDecision(true, "AssessmentInstance", inst.Id);
            }

            return new EvidenceAccessDecision(false, "AssessmentInstance", assessmentInstanceIds[0]);
        }

        // 2. Check TeacherFormResponse parent(s)
        var teacherFormIds = await context.TeacherFormResponses
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.AttachmentFileId == attachment.Id)
            .Select(r => r.TeacherFormId)
            .Distinct()
            .ToListAsync(ct);

        if (teacherFormIds.Count > 0)
        {
            var forms = await context.TeacherForms
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(f => teacherFormIds.Contains(f.Id) && !f.IsDeleted)
                .ToListAsync(ct);

            foreach (var form in forms)
            {
                if (CanReadTeacherForm(form, tenantContext))
                    return new EvidenceAccessDecision(true, "TeacherForm", form.Id);
            }

            return new EvidenceAccessDecision(false, "TeacherForm", teacherFormIds[0]);
        }

        // 3. Check CorrectiveActionUpdate / CorrectiveActionHistory parent(s)
        var actionIdsFromUpdates = await context.CorrectiveActionUpdates
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.EvidenceFileId == attachment.Id)
            .Select(u => u.CorrectiveActionId)
            .Distinct()
            .ToListAsync(ct);

        var actionIdsFromHistory = await context.CorrectiveActionHistories
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(h => h.EvidenceFileId == attachment.Id)
            .Select(h => h.CorrectiveActionId)
            .Distinct()
            .ToListAsync(ct);

        var actionIds = actionIdsFromUpdates.Concat(actionIdsFromHistory).Distinct().ToList();
        if (actionIds.Count > 0)
        {
            var actions = await context.CorrectiveActions
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(a => a.AssessmentInstance)
                .Where(a => actionIds.Contains(a.Id) && !a.IsDeleted)
                .ToListAsync(ct);

            foreach (var action in actions)
            {
                if (CanReadCorrectiveAction(action, tenantContext, uid))
                    return new EvidenceAccessDecision(true, "CorrectiveAction", action.Id);
            }

            return new EvidenceAccessDecision(false, "CorrectiveAction", actionIds[0]);
        }

        // 4. SchoolLogo: any authenticated user in the same tenant/school
        if (string.Equals(attachment.ParentEntityType, "SchoolLogo", StringComparison.Ordinal))
        {
            bool matchesLogoSchool = !attachment.SchoolId.HasValue ||
                                     !tenantContext.SchoolId.HasValue ||
                                     attachment.SchoolId.Value == tenantContext.SchoolId.Value ||
                                     tenantContext.HasRole(SystemRole.Owner) ||
                                     tenantContext.IsPlatformAdmin;
            return new EvidenceAccessDecision(matchesLogoSchool, attachment.ParentEntityType, attachment.ParentEntityId);
        }

        // 5. Unlinked / draft upload (not yet attached to a saved entity)
        if (tenantContext.IsPlatformAdmin)
            return new EvidenceAccessDecision(true, attachment.ParentEntityType, attachment.ParentEntityId);

        if (attachment.UploadedByUserId.HasValue)
        {
            bool isUploader = attachment.UploadedByUserId.Value == uid;
            bool sameSchool = !attachment.SchoolId.HasValue || !tenantContext.SchoolId.HasValue || attachment.SchoolId.Value == tenantContext.SchoolId.Value;
            bool sameBranch = !attachment.BranchId.HasValue || !tenantContext.ActiveBranchId.HasValue || attachment.BranchId.Value == tenantContext.ActiveBranchId.Value;
            return new EvidenceAccessDecision(isUploader && sameSchool && sameBranch, attachment.ParentEntityType, attachment.ParentEntityId);
        }

        // Legacy unlinked row without UploadedByUserId: restrict to school-level leadership in same school
        bool isLeadership = tenantContext.HasRole(SystemRole.Owner) ||
                            tenantContext.HasRole(SystemRole.Principal) ||
                            tenantContext.HasRole(SystemRole.AcademicHead);
        bool matchesSchool = !attachment.SchoolId.HasValue ||
                             (tenantContext.SchoolId.HasValue && attachment.SchoolId.Value == tenantContext.SchoolId.Value);

        return new EvidenceAccessDecision(isLeadership && matchesSchool, attachment.ParentEntityType, attachment.ParentEntityId);
    }

    public static async Task<EvidenceAccessDecision> CanDeleteAttachmentAsync(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        FileAttachment attachment,
        CancellationToken ct = default)
    {
        if (!tenantContext.UserId.HasValue || tenantContext.UserId.Value == Guid.Empty)
            return new EvidenceAccessDecision(false, null, null);

        if (tenantContext.TenantId == Guid.Empty || attachment.TenantId != tenantContext.TenantId)
            return new EvidenceAccessDecision(false, null, null);

        var uid = tenantContext.UserId.Value;

        // Linked to AssessmentResponse? Only allow deleting while Draft or Returned by the active evaluator
        var assessmentInstances = await context.AssessmentResponses
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.AttachmentFileId == attachment.Id)
            .Join(
                context.AssessmentInstances.IgnoreQueryFilters().Include(i => i.TaskOccurrence),
                r => r.AssessmentInstanceId,
                i => i.Id,
                (r, i) => i)
            .Where(i => !i.IsDeleted)
            .ToListAsync(ct);

        if (assessmentInstances.Count > 0)
        {
            foreach (var inst in assessmentInstances)
            {
                bool editableStatus = inst.Status == AssessmentStatus.Draft || inst.Status == AssessmentStatus.Returned;
                bool isAssignedEvaluator = inst.EvaluatorUserId == uid ||
                                           (inst.TaskOccurrence != null && inst.TaskOccurrence.AssigneeUserId == uid);
                bool sameSchool = tenantContext.SchoolId.HasValue && inst.SchoolId == tenantContext.SchoolId.Value;
                bool sameBranch = tenantContext.ActiveBranchId.HasValue && inst.BranchId == tenantContext.ActiveBranchId.Value;
                if (editableStatus && isAssignedEvaluator && sameSchool && sameBranch)
                    return new EvidenceAccessDecision(true, "AssessmentInstance", inst.Id);
            }
            return new EvidenceAccessDecision(false, "AssessmentInstance", assessmentInstances[0].Id);
        }

        // Linked to TeacherFormResponse? Only allow deleting while Draft by teacher owner or supervisor
        var teacherForms = await context.TeacherFormResponses
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.AttachmentFileId == attachment.Id)
            .Join(
                context.TeacherForms.IgnoreQueryFilters(),
                r => r.TeacherFormId,
                f => f.Id,
                (r, f) => f)
            .Where(f => !f.IsDeleted)
            .ToListAsync(ct);

        if (teacherForms.Count > 0)
        {
            foreach (var form in teacherForms)
            {
                if (form.Status == "Draft" && form.TeacherUserId == uid && CanReadTeacherForm(form, tenantContext))
                    return new EvidenceAccessDecision(true, "TeacherForm", form.Id);
            }
            return new EvidenceAccessDecision(false, "TeacherForm", teacherForms[0].Id);
        }

        // Linked to CorrectiveAction? Immutable once recorded in timeline/history
        bool isLinkedToCorrectiveAction =
            await context.CorrectiveActionUpdates.IgnoreQueryFilters().AnyAsync(u => u.EvidenceFileId == attachment.Id, ct) ||
            await context.CorrectiveActionHistories.IgnoreQueryFilters().AnyAsync(h => h.EvidenceFileId == attachment.Id, ct);
        if (isLinkedToCorrectiveAction)
            return new EvidenceAccessDecision(false, "CorrectiveAction", null);

        // Unlinked draft upload: uploader in same tenant/school/branch can delete
        if (attachment.UploadedByUserId == uid)
        {
            bool sameSchool = !attachment.SchoolId.HasValue || !tenantContext.SchoolId.HasValue || attachment.SchoolId.Value == tenantContext.SchoolId.Value;
            bool sameBranch = !attachment.BranchId.HasValue || !tenantContext.ActiveBranchId.HasValue || attachment.BranchId.Value == tenantContext.ActiveBranchId.Value;
            return new EvidenceAccessDecision(sameSchool && sameBranch, attachment.ParentEntityType, attachment.ParentEntityId);
        }

        return new EvidenceAccessDecision(false, null, null);
    }

    private static bool CanReadTeacherForm(TeacherForm form, ICurrentTenantContext tenantContext)
    {
        if (tenantContext.TenantId == Guid.Empty || form.TenantId != tenantContext.TenantId)
            return false;

        if (tenantContext.IsPlatformAdmin)
            return true;

        if (tenantContext.HasRole(SystemRole.Owner))
            return !tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == form.SchoolId;

        if (tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead))
            return tenantContext.SchoolId.HasValue && tenantContext.SchoolId.Value == form.SchoolId;

        if (tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
            tenantContext.HasRole(SystemRole.HOD) ||
            tenantContext.HasRole(SystemRole.SchoolAdmin))
        {
            return tenantContext.ActiveBranchId.HasValue &&
                   tenantContext.ActiveBranchId.Value == form.BranchId &&
                   (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == form.SchoolId);
        }

        if (tenantContext.UserId.HasValue && form.TeacherUserId == tenantContext.UserId.Value)
        {
            bool sameSchool = !tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == form.SchoolId;
            bool sameBranch = !tenantContext.ActiveBranchId.HasValue || tenantContext.ActiveBranchId.Value == form.BranchId;
            return sameSchool && sameBranch;
        }

        return false;
    }

    private static bool CanReadCorrectiveAction(CorrectiveAction action, ICurrentTenantContext tenantContext, Guid uid)
    {
        if (tenantContext.TenantId == Guid.Empty || action.TenantId != tenantContext.TenantId)
            return false;

        if (tenantContext.IsPlatformAdmin)
            return true;

        if (tenantContext.HasRole(SystemRole.Owner))
            return !tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == action.SchoolId;

        if (action.AssessmentInstance is { TargetType: AssessmentTargetType.Teacher } inst &&
            inst.TargetId == uid &&
            action.AssignedToUserId != uid)
        {
            return inst.Status == AssessmentStatus.Approved && inst.IsReleased;
        }

        if (tenantContext.HasRole(SystemRole.Principal) || tenantContext.HasRole(SystemRole.AcademicHead))
            return tenantContext.SchoolId.HasValue && tenantContext.SchoolId.Value == action.SchoolId;

        if (tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
            tenantContext.HasRole(SystemRole.HOD) ||
            tenantContext.HasRole(SystemRole.SchoolAdmin))
        {
            return tenantContext.ActiveBranchId.HasValue &&
                   tenantContext.ActiveBranchId.Value == action.BranchId &&
                   (!tenantContext.SchoolId.HasValue || tenantContext.SchoolId.Value == action.SchoolId);
        }

        if (action.AssignedToUserId == uid || action.CreatedByUserId == uid)
        {
            bool sameSchool = tenantContext.SchoolId.HasValue && tenantContext.SchoolId.Value == action.SchoolId;
            bool sameBranch = !tenantContext.ActiveBranchId.HasValue || tenantContext.ActiveBranchId.Value == action.BranchId;
            return sameSchool && sameBranch;
        }

        return false;
    }
}
