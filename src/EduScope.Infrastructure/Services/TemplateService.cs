using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Application.Services;
using EduScope.Contracts.Templates;
using EduScope.Domain.Entities.Templates;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EduScope.Infrastructure.Services;

public class TemplateService : ITemplateService
{
    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly TemplateHierarchyValidator _hierarchyValidator;
    private readonly AssessmentScoreCalculator _scoreCalculator;
    private readonly IAuditService _auditService;
    private readonly ILogger<TemplateService> _logger;

    public TemplateService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        TemplateHierarchyValidator hierarchyValidator,
        AssessmentScoreCalculator scoreCalculator,
        IAuditService auditService,
        ILogger<TemplateService> logger)
    {
        _context = context;
        _tenantContext = tenantContext;
        _hierarchyValidator = hierarchyValidator;
        _scoreCalculator = scoreCalculator;
        _auditService = auditService;
        _logger = logger;
    }

    public async Task<IReadOnlyList<AssessmentTemplateDto>> GetTemplatesAsync(
        Guid tenantId,
        Guid? schoolId = null,
        Guid? branchId = null,
        TemplateType? type = null,
        CancellationToken ct = default)
    {
        var query = _context.AssessmentTemplates
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId && !t.IsDeleted);

        if (schoolId.HasValue)
        {
            query = query.Where(t => t.SchoolId == null || t.SchoolId == schoolId.Value);
        }

        if (branchId.HasValue)
        {
            query = query.Where(t => t.BranchId == null || t.BranchId == branchId.Value);
        }

        if (type.HasValue)
        {
            query = query.Where(t => t.TemplateType == type.Value);
        }

        var templates = await query
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .OrderByDescending(t => t.CreatedAtUtc)
            .ToListAsync(ct);

        return templates.Select(t =>
        {
            var latestVer = t.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
            return new AssessmentTemplateDto
            {
                Id = t.Id,
                TenantId = t.TenantId,
                SchoolId = t.SchoolId,
                BranchId = t.BranchId,
                Code = t.Code,
                Name = t.Name,
                Description = t.Description,
                Category = t.Category,
                TargetType = t.TargetType,
                TemplateType = t.TemplateType,
                IsActive = t.IsActive,
                CurrentPublishedVersionId = t.CurrentPublishedVersionId,
                LatestVersionNumber = latestVer?.VersionNumber ?? 1,
                LatestVersionStatus = latestVer?.Status ?? TemplateStatus.Draft,
                CriteriaCount = latestVer?.Criteria.Count ?? 0,
                CreatedAtUtc = t.CreatedAtUtc,
                LastModifiedAtUtc = t.LastModifiedAtUtc
            };
        }).ToList();
    }

    public async Task<AssessmentTemplateDto?> GetTemplateByIdAsync(Guid id, CancellationToken ct = default)
    {
        var t = await _context.AssessmentTemplates
            .AsNoTracking()
            .Include(x => x.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(x => x.Id == id && !x.IsDeleted, ct);

        if (t == null) return null;

        var latestVer = t.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
        return new AssessmentTemplateDto
        {
            Id = t.Id,
            TenantId = t.TenantId,
            SchoolId = t.SchoolId,
            BranchId = t.BranchId,
            Code = t.Code,
            Name = t.Name,
            Description = t.Description,
            Category = t.Category,
            TargetType = t.TargetType,
            TemplateType = t.TemplateType,
            IsActive = t.IsActive,
            CurrentPublishedVersionId = t.CurrentPublishedVersionId,
            LatestVersionNumber = latestVer?.VersionNumber ?? 1,
            LatestVersionStatus = latestVer?.Status ?? TemplateStatus.Draft,
            CriteriaCount = latestVer?.Criteria.Count ?? 0,
            CreatedAtUtc = t.CreatedAtUtc,
            LastModifiedAtUtc = t.LastModifiedAtUtc
        };
    }

    public async Task<AssessmentTemplateDto> CreateTemplateAsync(
        Guid tenantId,
        CreateTemplateRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var exists = await _context.AssessmentTemplates
            .AnyAsync(t => t.TenantId == tenantId && t.Code == request.Code && !t.IsDeleted, ct);

        if (exists)
        {
            throw new InvalidOperationException($"A template with code '{request.Code}' already exists in this institution.");
        }

        var template = new AssessmentTemplate
        {
            TenantId = tenantId,
            SchoolId = request.SchoolId,
            BranchId = request.BranchId,
            Code = request.Code.Trim().ToUpperInvariant(),
            Name = request.Name.Trim(),
            Description = request.Description,
            Category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim(),
            TargetType = request.TargetType,
            TemplateType = request.TemplateType,
            IsActive = true
        };

        var initialVersion = new TemplateVersion
        {
            TenantId = tenantId,
            Template = template,
            VersionNumber = 1,
            Status = TemplateStatus.Draft,
            ChangeSummary = "Initial draft version"
        };

        template.Versions.Add(initialVersion);
        _context.AssessmentTemplates.Add(template);
        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = template.TenantId,
            SchoolId = template.SchoolId,
            BranchId = template.BranchId,
            Action = "Template.Created",
            Category = "Template",
            EntityType = nameof(AssessmentTemplate),
            EntityId = template.Id.ToString(),
            Summary = $"Created assessment template '{template.Name}' ({template.Code}).",
            NewValues = new { template.Code, template.Name, TemplateType = template.TemplateType.ToString(), TargetType = template.TargetType.ToString() }
        });
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Template '{Code}' ({Name}) created with initial Draft Version 1 by {User}", template.Code, template.Name, userEmail);

        return new AssessmentTemplateDto
        {
            Id = template.Id,
            TenantId = template.TenantId,
            SchoolId = template.SchoolId,
            BranchId = template.BranchId,
            Code = template.Code,
            Name = template.Name,
            Description = template.Description,
            Category = template.Category,
            TargetType = template.TargetType,
            TemplateType = template.TemplateType,
            IsActive = template.IsActive,
            CurrentPublishedVersionId = null,
            LatestVersionNumber = 1,
            LatestVersionStatus = TemplateStatus.Draft,
            CriteriaCount = 0,
            CreatedAtUtc = template.CreatedAtUtc
        };
    }

    public async Task<AssessmentTemplateDto> UpdateTemplateAsync(
        Guid id,
        UpdateTemplateRequest request,
        CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);

        if (template == null)
        {
            throw new KeyNotFoundException($"Template with ID '{id}' was not found.");
        }

        template.Name = request.Name.Trim();
        template.Description = request.Description;
        template.Category = request.Category.Trim();
        template.TargetType = request.TargetType;
        template.TemplateType = request.TemplateType;
        template.IsActive = request.IsActive;

        await _context.SaveChangesAsync(ct);

        var latestVer = template.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();
        return new AssessmentTemplateDto
        {
            Id = template.Id,
            TenantId = template.TenantId,
            SchoolId = template.SchoolId,
            BranchId = template.BranchId,
            Code = template.Code,
            Name = template.Name,
            Description = template.Description,
            Category = template.Category,
            TargetType = template.TargetType,
            TemplateType = template.TemplateType,
            IsActive = template.IsActive,
            CurrentPublishedVersionId = template.CurrentPublishedVersionId,
            LatestVersionNumber = latestVer?.VersionNumber ?? 1,
            LatestVersionStatus = latestVer?.Status ?? TemplateStatus.Draft,
            CriteriaCount = latestVer?.Criteria.Count ?? 0,
            CreatedAtUtc = template.CreatedAtUtc,
            LastModifiedAtUtc = template.LastModifiedAtUtc
        };
    }

    public async Task<bool> ArchiveTemplateAsync(Guid id, CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .Include(t => t.Versions)
            .FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted, ct);

        if (template == null) return false;

        template.IsActive = false;

        // Preserve published versions (immutability for historical forms); archive unreleased draft versions
        foreach (var ver in template.Versions.Where(v => v.Status == TemplateStatus.Draft))
        {
            ver.Status = TemplateStatus.Archived;
        }

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = template.TenantId,
            SchoolId = template.SchoolId,
            BranchId = template.BranchId,
            Action = "Template.Archived",
            Category = "Template",
            EntityType = nameof(AssessmentTemplate),
            EntityId = template.Id.ToString(),
            Summary = $"Archived assessment template '{template.Name}' ({template.Code}).",
            OldValues = new { IsActive = true },
            NewValues = new { IsActive = false }
        });

        await _context.SaveChangesAsync(ct);
        _logger.LogInformation("Template '{Code}' ({Name}) has been archived. Published versions preserved.", template.Code, template.Name);
        return true;
    }

    public async Task<IReadOnlyList<TemplateVersionDto>> GetVersionsAsync(Guid templateId, CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == templateId && !t.IsDeleted, ct);

        if (template == null) return Array.Empty<TemplateVersionDto>();

        var versions = await _context.TemplateVersions
            .AsNoTracking()
            .Where(v => v.TemplateId == templateId && !v.IsDeleted)
            .Include(v => v.Criteria)
            .OrderByDescending(v => v.VersionNumber)
            .ToListAsync(ct);

        return versions.Select(v => new TemplateVersionDto
        {
            Id = v.Id,
            TemplateId = v.TemplateId,
            TemplateName = template.Name,
            TemplateCode = template.Code,
            VersionNumber = v.VersionNumber,
            Status = v.Status,
            ChangeSummary = v.ChangeSummary,
            PublishedAtUtc = v.PublishedAtUtc,
            PublishedByUserId = v.PublishedByUserId,
            CreatedAtUtc = v.CreatedAtUtc,
            Criteria = BuildCriteriaTree(v.Criteria.ToList())
        }).ToList();
    }

    public async Task<TemplateVersionDto?> GetVersionDetailsAsync(Guid versionId, CancellationToken ct = default)
    {
        var ver = await _context.TemplateVersions
            .AsNoTracking()
            .Include(v => v.Template)
            .Include(v => v.Criteria)
            .FirstOrDefaultAsync(v => v.Id == versionId && !v.IsDeleted, ct);

        if (ver == null) return null;

        return new TemplateVersionDto
        {
            Id = ver.Id,
            TemplateId = ver.TemplateId,
            TemplateName = ver.Template?.Name ?? string.Empty,
            TemplateCode = ver.Template?.Code ?? string.Empty,
            VersionNumber = ver.VersionNumber,
            Status = ver.Status,
            ChangeSummary = ver.ChangeSummary,
            PublishedAtUtc = ver.PublishedAtUtc,
            PublishedByUserId = ver.PublishedByUserId,
            CreatedAtUtc = ver.CreatedAtUtc,
            Criteria = BuildCriteriaTree(ver.Criteria.ToList())
        };
    }

    public async Task<TemplateVersionDto?> GetCurrentPublishedVersionAsync(Guid templateId, CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == templateId && !t.IsDeleted, ct);

        if (template == null || !template.CurrentPublishedVersionId.HasValue)
        {
            return null;
        }

        return await GetVersionDetailsAsync(template.CurrentPublishedVersionId.Value, ct);
    }

    public async Task<TemplateVersionDto> PublishVersionAsync(
        Guid versionId,
        PublishTemplateVersionRequest request,
        Guid userId,
        string userEmail,
        CancellationToken ct = default)
    {
        var version = await _context.TemplateVersions
            .Include(v => v.Template)
            .Include(v => v.Criteria)
            .FirstOrDefaultAsync(v => v.Id == versionId && !v.IsDeleted, ct);

        if (version == null)
        {
            throw new KeyNotFoundException($"Template version with ID '{versionId}' was not found.");
        }

        if (version.Status == TemplateStatus.Published)
        {
            throw new InvalidOperationException("This template version is already published and is immutable.");
        }

        if (version.Status == TemplateStatus.Archived)
        {
            throw new InvalidOperationException("Cannot publish an archived template version.");
        }

        var criteriaList = version.Criteria.ToList();
        if (!_hierarchyValidator.ValidateTreeIntegrity(criteriaList, out var errors))
        {
            throw new InvalidOperationException("Cannot publish template version: " + string.Join(" ", errors));
        }

        version.Status = TemplateStatus.Published;
        version.PublishedAtUtc = DateTime.UtcNow;
        version.PublishedByUserId = userId;
        version.ChangeSummary = string.IsNullOrWhiteSpace(request.ChangeSummary)
            ? $"Published Version {version.VersionNumber}"
            : request.ChangeSummary.Trim();

        if (version.Template != null)
        {
            version.Template.CurrentPublishedVersionId = version.Id;
        }

        _auditService.Stage(new AuditEntryRequest
        {
            TenantId = version.TenantId,
            SchoolId = version.Template?.SchoolId,
            BranchId = version.Template?.BranchId,
            Action = "Template.Published",
            Category = "Template",
            EntityType = nameof(TemplateVersion),
            EntityId = version.Id.ToString(),
            Summary = $"Published version {version.VersionNumber} of assessment template '{version.Template?.Name ?? version.TemplateId.ToString()}'.",
            OldValues = new { Status = nameof(TemplateStatus.Draft) },
            NewValues = new { Status = nameof(TemplateStatus.Published), version.VersionNumber, version.ChangeSummary }
        });

        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Template Version {VersionNumber} of '{TemplateCode}' published successfully by {User}",
            version.VersionNumber, version.Template?.Code, userEmail);

        return new TemplateVersionDto
        {
            Id = version.Id,
            TemplateId = version.TemplateId,
            TemplateName = version.Template?.Name ?? string.Empty,
            TemplateCode = version.Template?.Code ?? string.Empty,
            VersionNumber = version.VersionNumber,
            Status = version.Status,
            ChangeSummary = version.ChangeSummary,
            PublishedAtUtc = version.PublishedAtUtc,
            PublishedByUserId = version.PublishedByUserId,
            CreatedAtUtc = version.CreatedAtUtc,
            Criteria = BuildCriteriaTree(criteriaList)
        };
    }

    public async Task<TemplateVersionDto> CreateNewDraftVersionAsync(
        Guid templateId,
        CreateNewVersionRequest request,
        string userEmail,
        CancellationToken ct = default)
    {
        var template = await _context.AssessmentTemplates
            .Include(t => t.Versions)
                .ThenInclude(v => v.Criteria)
            .FirstOrDefaultAsync(t => t.Id == templateId && !t.IsDeleted, ct);

        if (template == null)
        {
            throw new KeyNotFoundException($"Template with ID '{templateId}' was not found.");
        }

        // Check if an editable draft already exists
        var existingDraft = template.Versions.FirstOrDefault(v => v.Status == TemplateStatus.Draft && !v.IsDeleted);
        if (existingDraft != null)
        {
            return new TemplateVersionDto
            {
                Id = existingDraft.Id,
                TemplateId = existingDraft.TemplateId,
                TemplateName = template.Name,
                TemplateCode = template.Code,
                VersionNumber = existingDraft.VersionNumber,
                Status = existingDraft.Status,
                ChangeSummary = existingDraft.ChangeSummary,
                CreatedAtUtc = existingDraft.CreatedAtUtc,
                Criteria = BuildCriteriaTree(existingDraft.Criteria.ToList())
            };
        }

        int maxVersion = template.Versions.Any() ? template.Versions.Max(v => v.VersionNumber) : 0;
        int newVersionNumber = maxVersion + 1;

        var sourceVersion = template.Versions
            .Where(v => v.Status == TemplateStatus.Published && !v.IsDeleted)
            .OrderByDescending(v => v.VersionNumber)
            .FirstOrDefault() ?? template.Versions.OrderByDescending(v => v.VersionNumber).FirstOrDefault();

        var newVersion = new TemplateVersion
        {
            Id = Guid.NewGuid(),
            TenantId = template.TenantId,
            TemplateId = template.Id,
            VersionNumber = newVersionNumber,
            Status = TemplateStatus.Draft,
            ChangeSummary = string.IsNullOrWhiteSpace(request.VersionNotes)
                ? $"Draft branched from Version {sourceVersion?.VersionNumber ?? 1}"
                : request.VersionNotes.Trim()
        };

        // Deep clone criteria hierarchy if source version exists
        if (sourceVersion != null && sourceVersion.Criteria.Any())
        {
            var oldToNewMap = new Dictionary<Guid, Guid>();
            var clonedCriteria = new List<TemplateCriterion>();

            foreach (var old in sourceVersion.Criteria)
            {
                var newId = Guid.NewGuid();
                oldToNewMap[old.Id] = newId;

                var clone = new TemplateCriterion
                {
                    Id = newId,
                    TenantId = template.TenantId,
                    TemplateVersionId = newVersion.Id,
                    Code = old.Code,
                    Title = old.Title,
                    Description = old.Description,
                    ResponseType = old.ResponseType,
                    ScoringMode = old.ScoringMode,
                    MinScore = old.MinScore,
                    MaxScore = old.MaxScore,
                    Weight = old.Weight,
                    IsRequired = old.IsRequired,
                    AllowNotApplicable = old.AllowNotApplicable,
                    AllowRemarks = old.AllowRemarks,
                    RequireRemarks = old.RequireRemarks,
                    AllowEvidence = old.AllowEvidence,
                    RequireEvidence = old.RequireEvidence,
                    ChoiceOptionsJson = old.ChoiceOptionsJson,
                    ValidationRulesJson = old.ValidationRulesJson,
                    DisplayOrder = old.DisplayOrder
                };
                clonedCriteria.Add(clone);
            }

            // Map parents
            foreach (var old in sourceVersion.Criteria)
            {
                if (old.ParentId.HasValue && oldToNewMap.TryGetValue(old.ParentId.Value, out var newParentId))
                {
                    var clone = clonedCriteria.First(c => c.Id == oldToNewMap[old.Id]);
                    clone.ParentId = newParentId;
                }
            }

            foreach (var c in clonedCriteria)
            {
                newVersion.Criteria.Add(c);
            }
        }

        _context.TemplateVersions.Add(newVersion);
        await _context.SaveChangesAsync(ct);

        _logger.LogInformation("New Draft Version {VersionNumber} created for Template '{TemplateCode}' by {User}",
            newVersionNumber, template.Code, userEmail);

        return new TemplateVersionDto
        {
            Id = newVersion.Id,
            TemplateId = newVersion.TemplateId,
            TemplateName = template.Name,
            TemplateCode = template.Code,
            VersionNumber = newVersion.VersionNumber,
            Status = newVersion.Status,
            ChangeSummary = newVersion.ChangeSummary,
            CreatedAtUtc = newVersion.CreatedAtUtc,
            Criteria = BuildCriteriaTree(newVersion.Criteria.ToList())
        };
    }

    public async Task<TemplateCriterionDto> AddCriterionAsync(
        Guid versionId,
        CreateCriterionRequest request,
        CancellationToken ct = default)
    {
        var version = await _context.TemplateVersions
            .Include(v => v.Criteria)
            .FirstOrDefaultAsync(v => v.Id == versionId && !v.IsDeleted, ct);

        if (version == null)
        {
            throw new KeyNotFoundException($"Template version with ID '{versionId}' was not found.");
        }

        if (version.Status != TemplateStatus.Draft)
        {
            throw new InvalidOperationException("Criteria cannot be added to a published or archived template version. Please create a new draft version first.");
        }

        if (request.ParentId.HasValue)
        {
            var parentExists = version.Criteria.Any(c => c.Id == request.ParentId.Value);
            if (!parentExists)
            {
                throw new InvalidOperationException("The specified parent criterion does not exist in this template version.");
            }
        }

        int nextOrder = request.DisplayOrder;
        if (nextOrder <= 0)
        {
            var siblingOrders = version.Criteria
                .Where(c => c.ParentId == request.ParentId)
                .Select(c => c.DisplayOrder)
                .ToList();
            nextOrder = siblingOrders.Any() ? siblingOrders.Max() + 1 : 1;
        }

        var criterion = new TemplateCriterion
        {
            TenantId = version.TenantId,
            TemplateVersionId = version.Id,
            ParentId = request.ParentId,
            Code = string.IsNullOrWhiteSpace(request.Code) ? $"C{version.Criteria.Count + 1}" : request.Code.Trim(),
            Title = request.Title.Trim(),
            Description = request.Description,
            ResponseType = request.ResponseType,
            ScoringMode = request.ScoringMode,
            MinScore = request.MinScore,
            MaxScore = request.MaxScore,
            Weight = request.Weight,
            IsRequired = request.IsRequired,
            AllowNotApplicable = request.AllowNotApplicable,
            AllowRemarks = request.AllowRemarks,
            RequireRemarks = request.RequireRemarks,
            AllowEvidence = request.AllowEvidence,
            RequireEvidence = request.RequireEvidence,
            ChoiceOptionsJson = request.ChoiceOptionsJson,
            ValidationRulesJson = request.ValidationRulesJson,
            DisplayOrder = nextOrder
        };

        NormalizeAndValidateCriterionScoring(criterion);

        // Test cycle safety with candidate
        var testList = version.Criteria.ToList();
        testList.Add(criterion);
        if (!_hierarchyValidator.ValidateNoCycles(testList, out var cycleErr))
        {
            throw new InvalidOperationException(cycleErr);
        }

        _context.TemplateCriteria.Add(criterion);
        await _context.SaveChangesAsync(ct);

        return MapCriterionToDto(criterion, 0);
    }

    public async Task<TemplateCriterionDto> UpdateCriterionAsync(
        Guid criterionId,
        UpdateCriterionRequest request,
        CancellationToken ct = default)
    {
        var criterion = await _context.TemplateCriteria
            .Include(c => c.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(c => c.Id == criterionId, ct);

        if (criterion == null)
        {
            throw new KeyNotFoundException($"Criterion with ID '{criterionId}' was not found.");
        }

        if (criterion.TemplateVersion?.Status != TemplateStatus.Draft)
        {
            throw new InvalidOperationException("Criteria cannot be modified in a published or archived template version.");
        }

        var allCriteria = criterion.TemplateVersion.Criteria.ToList();

        if (request.UpdateParent && request.ParentId != criterion.ParentId)
        {
            if (!_hierarchyValidator.ValidateCanSetParent(allCriteria, criterionId, request.ParentId, out var parentErr))
            {
                throw new InvalidOperationException(parentErr);
            }
            criterion.ParentId = request.ParentId;
        }

        criterion.Code = string.IsNullOrWhiteSpace(request.Code) ? criterion.Code : criterion.Code == request.Code.Trim() ? criterion.Code : request.Code.Trim();
        criterion.Title = request.Title.Trim();
        criterion.Description = request.Description;
        criterion.ResponseType = request.ResponseType;
        criterion.ScoringMode = request.ScoringMode;
        criterion.MinScore = request.MinScore;
        criterion.MaxScore = request.MaxScore;
        criterion.Weight = request.Weight;
        criterion.IsRequired = request.IsRequired;
        criterion.AllowNotApplicable = request.AllowNotApplicable;
        criterion.AllowRemarks = request.AllowRemarks;
        criterion.RequireRemarks = request.RequireRemarks;
        criterion.AllowEvidence = request.AllowEvidence;
        criterion.RequireEvidence = request.RequireEvidence;
        criterion.ChoiceOptionsJson = request.ChoiceOptionsJson;
        criterion.ValidationRulesJson = request.ValidationRulesJson;
        if (request.DisplayOrder > 0)
        {
            criterion.DisplayOrder = request.DisplayOrder;
        }

        NormalizeAndValidateCriterionScoring(criterion);

        if (!_hierarchyValidator.ValidateNoCycles(allCriteria, out var cycleErr))
        {
            throw new InvalidOperationException(cycleErr);
        }

        await _context.SaveChangesAsync(ct);

        return MapCriterionToDto(criterion, 0);
    }

    public async Task<bool> DeleteCriterionAsync(Guid criterionId, CancellationToken ct = default)
    {
        var criterion = await _context.TemplateCriteria
            .Include(c => c.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(c => c.Id == criterionId, ct);

        if (criterion == null) return false;

        if (criterion.TemplateVersion?.Status != TemplateStatus.Draft)
        {
            throw new InvalidOperationException("Criteria cannot be deleted from a published or archived template version.");
        }

        var allCriteria = criterion.TemplateVersion.Criteria.ToList();
        var descendantIds = _hierarchyValidator.GetDescendantIds(allCriteria, criterionId);

        var toDelete = allCriteria.Where(c => c.Id == criterionId || descendantIds.Contains(c.Id)).ToList();
        _context.TemplateCriteria.RemoveRange(toDelete);
        await _context.SaveChangesAsync(ct);

        return true;
    }

    public async Task<TemplateVersionDto> SaveHierarchyAsync(
        Guid templateId,
        Guid versionId,
        SaveTemplateHierarchyRequest request,
        CancellationToken ct = default)
    {
        var version = await _context.TemplateVersions
            .Include(v => v.Template)
            .Include(v => v.Criteria)
            .FirstOrDefaultAsync(v => v.Id == versionId && v.TemplateId == templateId, ct);

        if (version == null)
        {
            throw new KeyNotFoundException($"Template version '{versionId}' for template '{templateId}' was not found.");
        }

        if (version.Status != TemplateStatus.Draft)
        {
            throw new InvalidOperationException("Cannot rearrange criteria on a published or archived template version. Please create a new draft version first.");
        }

        var existingCriteria = version.Criteria.ToList();
        var submittedNodes = request.Nodes ?? new List<HierarchyNodeInput>();

        if (submittedNodes.Count != existingCriteria.Count)
        {
            throw new InvalidOperationException($"Submitted hierarchy node count ({submittedNodes.Count}) does not match existing criteria count ({existingCriteria.Count}).");
        }

        var submittedIds = submittedNodes.Select(n => n.CriterionId).ToList();
        if (submittedIds.Distinct().Count() != existingCriteria.Count)
        {
            throw new InvalidOperationException("Duplicate criterion IDs detected in submitted hierarchy.");
        }

        var existingMap = existingCriteria.ToDictionary(c => c.Id);
        foreach (var node in submittedNodes)
        {
            if (!existingMap.ContainsKey(node.CriterionId))
            {
                throw new InvalidOperationException($"Criterion '{node.CriterionId}' does not belong to this template version.");
            }
            if (node.ParentId.HasValue && !existingMap.ContainsKey(node.ParentId.Value))
            {
                throw new InvalidOperationException($"Target parent '{node.ParentId.Value}' does not belong to this template version.");
            }
            if (node.ParentId == node.CriterionId)
            {
                throw new InvalidOperationException("A criterion cannot be moved under itself.");
            }
        }

        // Apply candidate hierarchy in memory and validate cycle-free tree before saving
        foreach (var node in submittedNodes)
        {
            var crit = existingMap[node.CriterionId];
            crit.ParentId = node.ParentId;
            crit.DisplayOrder = node.DisplayOrder;
        }

        if (!_hierarchyValidator.ValidateNoCycles(existingCriteria, out var cycleErr))
        {
            throw new InvalidOperationException(cycleErr ?? "Circular hierarchy dependency detected.");
        }

        // Normalize DisplayOrder (1..N) within each parent group
        foreach (var group in existingCriteria.GroupBy(c => c.ParentId))
        {
            int seq = 1;
            foreach (var item in group.OrderBy(c => c.DisplayOrder).ThenBy(c => c.Id))
            {
                item.DisplayOrder = seq++;
            }
        }

        await _context.SaveChangesAsync(ct);

        return (await GetVersionDetailsAsync(version.Id, ct))!;
    }

    private static void NormalizeAndValidateCriterionScoring(TemplateCriterion criterion)
    {
        if (criterion.ResponseType == CriterionResponseType.Informational)
        {
            criterion.ScoringMode = CriterionScoringMode.NoneGroup;
        }

        if (criterion.ScoringMode == CriterionScoringMode.NoneGroup)
        {
            criterion.MinScore = 0m;
            criterion.MaxScore = 0m;
            criterion.Weight = 0m;
            criterion.IsRequired = false;
            criterion.AllowNotApplicable = false;
            criterion.RequireRemarks = false;
            criterion.RequireEvidence = false;
            return;
        }

        if (criterion.ScoringMode == CriterionScoringMode.Derived)
        {
            criterion.MinScore = 0m;
            criterion.MaxScore = 0m;
            criterion.IsRequired = false;
            if (criterion.Weight < 0m)
            {
                throw new InvalidOperationException("Weight cannot be negative.");
            }
            return;
        }

        if (criterion.MaxScore < criterion.MinScore)
        {
            throw new InvalidOperationException("Max Score cannot be less than Min Score.");
        }

        if (criterion.Weight < 0m)
        {
            throw new InvalidOperationException("Weight cannot be negative.");
        }
    }

    public async Task<bool> MoveCriterionAsync(
        Guid criterionId,
        MoveCriterionRequest request,
        CancellationToken ct = default)
    {
        var criterion = await _context.TemplateCriteria
            .Include(c => c.TemplateVersion)
                .ThenInclude(v => v!.Criteria)
            .FirstOrDefaultAsync(c => c.Id == criterionId, ct);

        if (criterion == null) return false;

        if (criterion.TemplateVersion?.Status != TemplateStatus.Draft)
        {
            throw new InvalidOperationException("Criteria ordering cannot be modified on a published template version.");
        }

        var allCriteria = criterion.TemplateVersion.Criteria.ToList();

        // Handle explicit reparenting only
        if (request.ChangeParent || string.Equals(request.Direction, "reparent", StringComparison.OrdinalIgnoreCase))
        {
            if (request.NewParentId != criterion.ParentId)
            {
                if (!_hierarchyValidator.ValidateCanSetParent(allCriteria, criterionId, request.NewParentId, out var err))
                {
                    throw new InvalidOperationException(err);
                }
                criterion.ParentId = request.NewParentId;
                criterion.DisplayOrder = allCriteria.Count(c => c.ParentId == request.NewParentId) + 1;
                await _context.SaveChangesAsync(ct);
                return true;
            }
            return false;
        }

        // Handle Move Up / Move Down strictly among siblings sharing the same ParentId
        var siblings = allCriteria
            .Where(c => c.ParentId == criterion.ParentId)
            .OrderBy(c => c.DisplayOrder)
            .ThenBy(c => c.Code)
            .ToList();

        int currentIndex = siblings.FindIndex(c => c.Id == criterionId);
        if (currentIndex < 0) return false;

        int targetIndex = -1;
        if (string.Equals(request.Direction, "up", StringComparison.OrdinalIgnoreCase))
        {
            if (currentIndex > 0)
            {
                targetIndex = currentIndex - 1;
            }
        }
        else if (string.Equals(request.Direction, "down", StringComparison.OrdinalIgnoreCase))
        {
            if (currentIndex < siblings.Count - 1)
            {
                targetIndex = currentIndex + 1;
            }
        }

        if (targetIndex >= 0)
        {
            var temp = siblings[currentIndex];
            siblings[currentIndex] = siblings[targetIndex];
            siblings[targetIndex] = temp;

            for (int i = 0; i < siblings.Count; i++)
            {
                siblings[i].DisplayOrder = i + 1;
            }

            await _context.SaveChangesAsync(ct);
            return true;
        }

        return false;
    }

    public async Task<ScoreCalculationPreviewResponse> PreviewCalculateScoreAsync(
        ScoreCalculationPreviewRequest request,
        CancellationToken ct = default)
    {
        var version = await _context.TemplateVersions
            .AsNoTracking()
            .Include(v => v.Criteria)
            .FirstOrDefaultAsync(v => v.Id == request.TemplateVersionId, ct);

        if (version == null)
        {
            throw new KeyNotFoundException($"Template version with ID '{request.TemplateVersionId}' was not found.");
        }

        var criteriaList = version.Criteria.ToList();
        var validationErrors = new List<string>();

        // Check required criteria
        var responseMap = request.Responses.ToDictionary(r => r.CriterionId);
        foreach (var c in criteriaList)
        {
            if (c.IsRequired && c.ScoringMode != CriterionScoringMode.NoneGroup)
            {
                if (!responseMap.TryGetValue(c.Id, out var resp) ||
                    (!resp.IsNotApplicable && !resp.NumericScore.HasValue && string.IsNullOrWhiteSpace(resp.StringValue)))
                {
                    validationErrors.Add($"Criterion '{c.Title}' ({c.Code}) is required.");
                }
            }
        }

        var evalResponses = request.Responses.Select(r => new CriterionResponseEvaluation
        {
            CriterionId = r.CriterionId,
            NumericScore = r.NumericScore,
            StringValue = r.StringValue,
            IsNotApplicable = r.IsNotApplicable,
            NotApplicableReason = r.NotApplicableReason
        }).ToList();

        var result = _scoreCalculator.Calculate(criteriaList, evalResponses);

        var dictScores = new Dictionary<Guid, decimal>();
        foreach (var kvp in result.CriterionScores)
        {
            if (kvp.Value.HasValue)
            {
                dictScores[kvp.Key] = kvp.Value.Value;
            }
        }

        return new ScoreCalculationPreviewResponse
        {
            RawScoreEarned = result.RawScoreEarned,
            MaxScorePossible = result.MaxScorePossible,
            NormalizedPercentage = result.NormalizedPercentage,
            IsFullyScored = validationErrors.Count == 0 && result.HasApplicableCriteria,
            CriterionScores = dictScores,
            ValidationErrors = validationErrors
        };
    }

    private static List<TemplateCriterionDto> BuildCriteriaTree(List<TemplateCriterion> allCriteria)
    {
        var rootCriteria = allCriteria
            .Where(c => c.ParentId == null)
            .OrderBy(c => c.DisplayOrder)
            .ToList();

        var childLookup = allCriteria
            .Where(c => c.ParentId.HasValue)
            .ToLookup(c => c.ParentId!.Value);

        var result = new List<TemplateCriterionDto>();
        foreach (var root in rootCriteria)
        {
            result.Add(PopulateCriterionRecursive(root, childLookup, 0));
        }

        return result;
    }

    private static TemplateCriterionDto PopulateCriterionRecursive(
        TemplateCriterion criterion,
        ILookup<Guid, TemplateCriterion> childLookup,
        int level)
    {
        var dto = MapCriterionToDto(criterion, level);
        var children = childLookup[criterion.Id].OrderBy(c => c.DisplayOrder).ToList();

        foreach (var child in children)
        {
            dto.Children.Add(PopulateCriterionRecursive(child, childLookup, level + 1));
        }

        return dto;
    }

    private static TemplateCriterionDto MapCriterionToDto(TemplateCriterion c, int level)
    {
        return new TemplateCriterionDto
        {
            Id = c.Id,
            TemplateVersionId = c.TemplateVersionId,
            ParentId = c.ParentId,
            Code = c.Code,
            Title = c.Title,
            Description = c.Description,
            ResponseType = c.ResponseType,
            ScoringMode = c.ScoringMode,
            MinScore = c.MinScore,
            MaxScore = c.MaxScore,
            Weight = c.Weight,
            IsRequired = c.IsRequired,
            AllowNotApplicable = c.AllowNotApplicable,
            AllowRemarks = c.AllowRemarks,
            RequireRemarks = c.RequireRemarks,
            AllowEvidence = c.AllowEvidence,
            RequireEvidence = c.RequireEvidence,
            ChoiceOptionsJson = c.ChoiceOptionsJson,
            ValidationRulesJson = c.ValidationRulesJson,
            DisplayOrder = c.DisplayOrder,
            Level = level
        };
    }
}
