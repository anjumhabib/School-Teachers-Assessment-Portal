using EduScope.Domain.Entities.Storage;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

internal static class EvidenceLinkingHelper
{
    public static async Task<Dictionary<Guid, FileAttachment>> ValidateAndLinkAsync(
        EduScopeDbContext context,
        Guid tenantId,
        Guid schoolId,
        Guid? branchId,
        Guid currentUserId,
        string parentEntityType,
        Guid parentEntityId,
        IEnumerable<Guid?> requestedFileIds,
        IReadOnlySet<Guid>? existingParentFileIds = null,
        CancellationToken ct = default)
    {
        var requested = requestedFileIds
            .Where(id => id.HasValue && id.Value != Guid.Empty)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        var result = new Dictionary<Guid, FileAttachment>();
        if (requested.Count == 0)
            return result;

        var files = await context.FileAttachments
            .IgnoreQueryFilters()
            .Where(f => requested.Contains(f.Id) && f.TenantId == tenantId && !f.IsDeleted)
            .ToListAsync(ct);

        if (files.Count != requested.Count)
        {
            throw new InvalidOperationException(
                "One or more referenced evidence files were not found or belong to another organization.");
        }

        // Validate all files before mutating any state
        var toLink = new List<FileAttachment>();
        foreach (var file in files)
        {
            bool hasExplicitParent = file.ParentEntityId.HasValue || !string.IsNullOrWhiteSpace(file.ParentEntityType);
            if (hasExplicitParent)
            {
                if (!string.Equals(file.ParentEntityType, parentEntityType, StringComparison.Ordinal) ||
                    file.ParentEntityId != parentEntityId)
                {
                    throw new InvalidOperationException(
                        "The referenced evidence file is already linked to another record.");
                }

                result[file.Id] = file;
                continue;
            }

            bool isExistingOnThisParent = existingParentFileIds != null && existingParentFileIds.Contains(file.Id);
            if (isExistingOnThisParent)
            {
                // Preserve historical attachment in its original parent context without rewriting metadata
                if (file.StorageKey != null)
                {
                    toLink.Add(file);
                }
                result[file.Id] = file;
                continue;
            }

            // Unlinked file being newly attached: enforce school, branch, and uploader ownership
            if (file.SchoolId.HasValue && file.SchoolId.Value != schoolId)
            {
                throw new InvalidOperationException(
                    "The referenced evidence file belongs to another school.");
            }

            if (file.BranchId.HasValue && branchId.HasValue && file.BranchId.Value != branchId.Value)
            {
                throw new InvalidOperationException(
                    "The referenced evidence file belongs to another branch.");
            }

            if (!file.UploadedByUserId.HasValue ||
                file.UploadedByUserId.Value == Guid.Empty ||
                currentUserId == Guid.Empty ||
                file.UploadedByUserId.Value != currentUserId)
            {
                throw new InvalidOperationException(
                    "You can only attach evidence files that you uploaded.");
            }

            // Guard against claiming an unlinked historical file already referenced by another parent
            bool referencedElsewhere =
                await context.AssessmentResponses.IgnoreQueryFilters()
                    .AnyAsync(r => r.AttachmentFileId == file.Id &&
                                   (parentEntityType != "AssessmentResponse" || r.AssessmentInstanceId != parentEntityId), ct) ||
                await context.TeacherFormResponses.IgnoreQueryFilters()
                    .AnyAsync(r => r.AttachmentFileId == file.Id &&
                                   (parentEntityType != "TeacherFormResponse" || r.TeacherFormId != parentEntityId), ct) ||
                await context.CorrectiveActionUpdates.IgnoreQueryFilters()
                    .AnyAsync(u => u.EvidenceFileId == file.Id &&
                                   (parentEntityType != "CorrectiveAction" || u.CorrectiveActionId != parentEntityId), ct) ||
                await context.CorrectiveActionHistories.IgnoreQueryFilters()
                    .AnyAsync(h => h.EvidenceFileId == file.Id &&
                                   (parentEntityType != "CorrectiveAction" || h.CorrectiveActionId != parentEntityId), ct);

            if (referencedElsewhere)
            {
                throw new InvalidOperationException(
                    "The referenced evidence file is already linked to another record.");
            }

            toLink.Add(file);
            result[file.Id] = file;
        }

        foreach (var file in toLink)
        {
            file.ParentEntityType = parentEntityType;
            file.ParentEntityId = parentEntityId;
        }

        return result;
    }
}
