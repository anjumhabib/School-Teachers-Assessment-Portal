using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.TeacherForms;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class TeacherFormService : ITeacherFormService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly ILogger<TeacherFormService> _logger;

    public TeacherFormService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        ILogger<TeacherFormService> logger)
    {
        _context = context;
        _tenantContext = tenantContext;
        _logger = logger;
    }

    public async Task<TeacherFormDto> AssignFormAsync(
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        AssignTeacherFormRequest request,
        string assignedByEmail,
        CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.TenantId == tenantId && !t.IsDeleted, ct);

        if (template == null)
        {
            throw new KeyNotFoundException($"Template with ID '{request.TemplateId}' was not found.");
        }

        if (!template.IsActive)
        {
            throw new InvalidOperationException($"Template '{template.Name}' ({template.Code}) is inactive or archived and cannot be selected for new assignments.");
        }

        var publishedVersion = template.Versions
            .FirstOrDefault(v => v.Id == template.CurrentPublishedVersionId && v.Status == TemplateStatus.Published);

        if (publishedVersion == null)
        {
            publishedVersion = template.Versions
                .Where(v => v.Status == TemplateStatus.Published)
                .OrderByDescending(v => v.VersionNumber)
                .FirstOrDefault();
        }

        if (publishedVersion == null)
        {
            throw new InvalidOperationException($"Template '{template.Name}' does not have any published version to assign.");
        }

        var teacherUser = await _context.DomainUsers
            .FirstOrDefaultAsync(u =>
                u.Id == request.TeacherUserId &&
                !u.IsDeleted &&
                u.TenantMemberships.Any(m => m.TenantId == tenantId && !m.IsDeleted), ct);

        if (teacherUser == null)
        {
            throw new InvalidOperationException("Selected teacher was not found in this organization.");
        }

        string teacherName = teacherUser.FullName;

        string gradeName = string.Empty;
        string sectionName = string.Empty;
        if (request.ClassSectionId.HasValue)
        {
            var sec = await _context.ClassSections
                .Include(s => s.GradeClass)
                .FirstOrDefaultAsync(s => s.Id == request.ClassSectionId.Value, ct);
            if (sec != null)
            {
                gradeName = sec.GradeClass?.Name ?? string.Empty;
                sectionName = sec.SectionName;
            }
        }

        string subjectName = string.Empty;
        if (request.SubjectId.HasValue)
        {
            var sub = await _context.SubjectMasters
                .FirstOrDefaultAsync(s => s.Id == request.SubjectId.Value, ct);
            if (sub != null)
            {
                subjectName = sub.Name;
            }
        }

        var form = new TeacherForm
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            TemplateId = template.Id,
            TemplateVersionId = publishedVersion.Id,
            TeacherUserId = request.TeacherUserId,
            TeacherName = teacherName,
            AcademicSessionId = request.AcademicSessionId,
            ClassSectionId = request.ClassSectionId,
            SubjectId = request.SubjectId,
            Title = string.IsNullOrWhiteSpace(request.Title) ? template.Name : request.Title.Trim(),
            GradeName = !string.IsNullOrWhiteSpace(gradeName) ? $"{gradeName}-{sectionName}".Trim('-') : string.Empty,
            SubjectName = subjectName,
            ReportingPeriod = request.ReportingPeriod,
            FormDate = DateTime.UtcNow.Date,
            DueDate = request.DueDate,
            Status = "Draft",
            Remarks = request.InitialRemarks ?? string.Empty
        };

        if (publishedVersion.Criteria != null)
        {
            foreach (var crit in publishedVersion.Criteria)
            {
                form.Responses.Add(new TeacherFormResponse
                {
                    TenantId = tenantId,
                    CriterionId = crit.Id,
                    Criterion = crit
                });
            }
        }

        _context.TeacherForms.Add(form);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Assigned Teacher Form '{Title}' ({FormId}) to {TeacherName} by {User}",
            form.Title, form.Id, teacherName, assignedByEmail);

        return MapFormToDto(form, template.Name, template.Code);
    }

    public async Task<IReadOnlyList<TeacherFormDto>> GetTeacherFormsAsync(
        Guid tenantId,
        Guid? branchId = null,
        Guid? teacherUserId = null,
        string? status = null,
        CancellationToken ct = default)
    {
        var query = _context.TeacherForms
            .AsNoTracking()
            .Where(f => f.TenantId == tenantId && !f.IsDeleted);

        if (branchId.HasValue)
        {
            query = query.Where(f => f.BranchId == branchId.Value);
        }

        if (teacherUserId.HasValue)
        {
            query = query.Where(f => f.TeacherUserId == teacherUserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(f => f.Status == status);
        }

        var forms = await query
            .AsSplitQuery()
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(f => f.Responses)
                .ThenInclude(r => r.Criterion)
            .OrderByDescending(f => f.CreatedAtUtc)
            .ToListAsync(ct);

        return forms.Select(f => MapFormToDto(
            f,
            f.TemplateVersion?.Template?.Name ?? f.Title,
            f.TemplateVersion?.Template?.Code ?? string.Empty
        )).ToList();
    }

    public async Task<TeacherFormDto?> GetTeacherFormByIdAsync(
        Guid id,
        Guid? requestingUserId = null,
        bool isSupervisor = false,
        CancellationToken ct = default)
    {
        if (_tenantContext.TenantId == Guid.Empty)
            return null;

        var form = await _context.TeacherForms
            .AsNoTracking()
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(f => f.Responses)
                .ThenInclude(r => r.Criterion)
            .FirstOrDefaultAsync(f => f.Id == id && f.TenantId == _tenantContext.TenantId && !f.IsDeleted, ct);

        if (form == null) return null;

        if (!isSupervisor && requestingUserId.HasValue && form.TeacherUserId != requestingUserId.Value)
        {
            throw new UnauthorizedAccessException("You are not authorized to access this teacher form.");
        }

        return MapFormToDto(
            form,
            form.TemplateVersion?.Template?.Name ?? form.Title,
            form.TemplateVersion?.Template?.Code ?? string.Empty);
    }

    public async Task<TeacherFormDto> SaveDraftAsync(
        Guid formId,
        SaveTeacherFormDraftRequest request,
        Guid currentUserId,
        bool isSupervisor = false,
        CancellationToken ct = default)
    {
        if (_tenantContext.TenantId == Guid.Empty)
            throw new UnauthorizedAccessException("Active tenant context is required.");

        var form = await _context.TeacherForms
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(f => f.Responses)
            .FirstOrDefaultAsync(f => f.Id == formId && f.TenantId == _tenantContext.TenantId && !f.IsDeleted, ct);

        if (form == null)
        {
            throw new KeyNotFoundException($"Teacher form with ID '{formId}' was not found.");
        }

        if (!isSupervisor && form.TeacherUserId != currentUserId)
        {
            throw new UnauthorizedAccessException("You are not authorized to modify this teacher form.");
        }

        if (form.Status != "Draft")
        {
            throw new InvalidOperationException("Cannot edit a form that has already been submitted.");
        }

        form.CoveragePercentage = request.CoveragePercentage;
        form.Remarks = request.GeneralRemarks ?? string.Empty;

        await SyncResponsesAsync(form, request.Responses, currentUserId, ct);

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Saved draft for Teacher Form '{Title}' ({FormId})", form.Title, form.Id);

        return MapFormToDto(
            form,
            form.TemplateVersion?.Template?.Name ?? form.Title,
            form.TemplateVersion?.Template?.Code ?? string.Empty);
    }

    public async Task<TeacherFormDto> SubmitFormAsync(
        Guid formId,
        SubmitTeacherFormRequest request,
        Guid currentUserId,
        bool isSupervisor = false,
        CancellationToken ct = default)
    {
        if (_tenantContext.TenantId == Guid.Empty)
            throw new UnauthorizedAccessException("Active tenant context is required.");

        var form = await _context.TeacherForms
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .Include(f => f.Responses)
            .FirstOrDefaultAsync(f => f.Id == formId && f.TenantId == _tenantContext.TenantId && !f.IsDeleted, ct);

        if (form == null)
        {
            throw new KeyNotFoundException($"Teacher form with ID '{formId}' was not found.");
        }

        if (!isSupervisor && form.TeacherUserId != currentUserId)
        {
            throw new UnauthorizedAccessException("You are not authorized to submit this teacher form.");
        }

        if (form.Status != "Draft")
        {
            throw new InvalidOperationException("This teacher form is already submitted.");
        }

        await SyncResponsesAsync(form, request.Responses, currentUserId, ct);

        // Validation against criteria
        if (form.TemplateVersion?.Criteria != null)
        {
            var responseMap = form.Responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.First());
            var validationErrors = new List<string>();

            foreach (var c in form.TemplateVersion.Criteria)
            {
                // Skip only pure section header groups with children and informational response type
                if (c.Children.Count > 0 && c.ResponseType == CriterionResponseType.Informational)
                    continue;

                responseMap.TryGetValue(c.Id, out var resp);

                if (c.IsRequired)
                {
                    if (resp == null || (!resp.IsNotApplicable && !resp.NumericScore.HasValue && string.IsNullOrWhiteSpace(resp.StringValue)))
                    {
                        validationErrors.Add($"Field '{c.Title}' is required.");
                    }
                }

                if (resp != null)
                {
                    if (c.RequireRemarks && string.IsNullOrWhiteSpace(resp.Remarks))
                    {
                        validationErrors.Add($"Remarks are required for '{c.Title}'.");
                    }

                    if (c.RequireEvidence && (!resp.AttachmentFileId.HasValue || resp.AttachmentFileId.Value == Guid.Empty))
                    {
                        validationErrors.Add($"Evidence attachment is required for '{c.Title}'.");
                    }

                    if (resp.IsNotApplicable && string.IsNullOrWhiteSpace(resp.NotApplicableReason))
                    {
                        validationErrors.Add($"Justification reason is required when marking '{c.Title}' as N/A.");
                    }
                }
            }

            if (validationErrors.Count > 0)
            {
                throw new InvalidOperationException("Validation failed for form submission: " + string.Join(" ", validationErrors));
            }
        }

        form.CoveragePercentage = request.CoveragePercentage;
        form.Remarks = request.GeneralRemarks ?? string.Empty;

        form.Status = "Submitted";
        form.SubmittedAtUtc = DateTime.UtcNow;

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Submitted Teacher Form '{Title}' ({FormId}) by User {UserId}",
            form.Title, form.Id, currentUserId);

        return MapFormToDto(
            form,
            form.TemplateVersion?.Template?.Name ?? form.Title,
            form.TemplateVersion?.Template?.Code ?? string.Empty);
    }

    public async Task<TeacherFormDto> ReviewFormAsync(
        Guid formId,
        Guid reviewerUserId,
        string reviewerName,
        string? reviewRemarks,
        CancellationToken ct = default)
    {
        if (_tenantContext.TenantId == Guid.Empty)
            throw new UnauthorizedAccessException("Active tenant context is required.");

        var form = await _context.TeacherForms
            .Include(f => f.TemplateVersion)
                .ThenInclude(v => v!.Template)
            .Include(f => f.Responses)
            .FirstOrDefaultAsync(f => f.Id == formId && f.TenantId == _tenantContext.TenantId && !f.IsDeleted, ct);

        if (form == null)
        {
            throw new KeyNotFoundException($"Teacher form with ID '{formId}' was not found.");
        }

        form.Status = "Reviewed";
        form.ReviewedAtUtc = DateTime.UtcNow;
        form.ReviewedByUserId = reviewerUserId;
        if (!string.IsNullOrWhiteSpace(reviewRemarks))
        {
            form.Remarks = string.IsNullOrWhiteSpace(form.Remarks) 
                ? $"[Review by {reviewerName}]: {reviewRemarks}" 
                : $"{form.Remarks}\n[Review by {reviewerName}]: {reviewRemarks}";
        }

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Reviewed Teacher Form '{Title}' ({FormId}) by Reviewer {ReviewerName}",
            form.Title, form.Id, reviewerName);

        return MapFormToDto(
            form,
            form.TemplateVersion?.Template?.Name ?? form.Title,
            form.TemplateVersion?.Template?.Code ?? string.Empty);
    }

    private async Task SyncResponsesAsync(TeacherForm form, List<TeacherFormResponseItem> incomingResponses, Guid currentUserId, CancellationToken ct)
    {
        var existingParentFileIds = form.Responses
            .Where(r => r.AttachmentFileId.HasValue && r.AttachmentFileId.Value != Guid.Empty)
            .Select(r => r.AttachmentFileId!.Value)
            .ToHashSet();

        var fileMap = await EvidenceLinkingHelper.ValidateAndLinkAsync(
            _context,
            form.TenantId,
            form.SchoolId,
            form.BranchId,
            currentUserId,
            "TeacherFormResponse",
            form.Id,
            incomingResponses.Select(r => r.AttachmentFileId),
            existingParentFileIds,
            ct);

        var existingMap = form.Responses.GroupBy(r => r.CriterionId).ToDictionary(g => g.Key, g => g.First());

        foreach (var item in incomingResponses)
        {
            string? resolvedFileName = null;
            if (item.AttachmentFileId.HasValue && fileMap.TryGetValue(item.AttachmentFileId.Value, out var fileEntity))
            {
                resolvedFileName = fileEntity.OriginalFileName;
            }

            if (existingMap.TryGetValue(item.CriterionId, out var existing))
            {
                existing.NumericScore = item.NumericScore;
                existing.StringValue = item.StringValue;
                existing.IsNotApplicable = item.IsNotApplicable;
                existing.NotApplicableReason = item.NotApplicableReason;
                existing.Remarks = item.Remarks;
                existing.AttachmentFileId = item.AttachmentFileId;
                existing.AttachmentFileName = resolvedFileName;
            }
            else
            {
                var newResp = new TeacherFormResponse
                {
                    TenantId = form.TenantId,
                    TeacherFormId = form.Id,
                    CriterionId = item.CriterionId,
                    NumericScore = item.NumericScore,
                    StringValue = item.StringValue,
                    IsNotApplicable = item.IsNotApplicable,
                    NotApplicableReason = item.NotApplicableReason,
                    Remarks = item.Remarks,
                    AttachmentFileId = item.AttachmentFileId,
                    AttachmentFileName = resolvedFileName
                };
                _context.TeacherFormResponses.Add(newResp);
                if (!form.Responses.Contains(newResp))
                {
                    form.Responses.Add(newResp);
                }
            }
        }
    }

    private static TeacherFormDto MapFormToDto(TeacherForm form, string templateName, string templateCode)
    {
        return new TeacherFormDto
        {
            Id = form.Id,
            TenantId = form.TenantId,
            SchoolId = form.SchoolId,
            BranchId = form.BranchId,
            TemplateId = form.TemplateId,
            TemplateVersionId = form.TemplateVersionId,
            TemplateName = templateName,
            TemplateCode = templateCode,
            TeacherUserId = form.TeacherUserId,
            TeacherName = form.TeacherName,
            AcademicSessionId = form.AcademicSessionId,
            ClassSectionId = form.ClassSectionId,
            GradeName = form.GradeName,
            SubjectId = form.SubjectId,
            SubjectName = form.SubjectName,
            Title = form.Title,
            ReportingPeriod = form.ReportingPeriod,
            FormDate = form.FormDate,
            DueDate = form.DueDate,
            CoveragePercentage = form.CoveragePercentage,
            Remarks = form.Remarks,
            Status = form.Status,
            SubmittedAtUtc = form.SubmittedAtUtc,
            ReviewedAtUtc = form.ReviewedAtUtc,
            CreatedAtUtc = form.CreatedAtUtc,
            Responses = form.Responses.Select(r => new TeacherFormResponseDto
            {
                Id = r.Id,
                CriterionId = r.CriterionId,
                CriterionCode = r.Criterion?.Code ?? string.Empty,
                CriterionTitle = r.Criterion?.Title ?? string.Empty,
                NumericScore = r.NumericScore,
                StringValue = r.StringValue,
                IsNotApplicable = r.IsNotApplicable,
                NotApplicableReason = r.NotApplicableReason,
                Remarks = r.Remarks,
                AttachmentFileId = r.AttachmentFileId,
                AttachmentFileName = r.AttachmentFileName
            }).ToList()
        };
    }
}
