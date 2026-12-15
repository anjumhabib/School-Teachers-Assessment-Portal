using System.Text.Json;
using EduScope.Application.Common.Helpers;
using EduScope.Application.Common.Interfaces;
using EduScope.Application.Interfaces;
using EduScope.Contracts.Quality;
using EduScope.Domain.Entities.Assessments;
using EduScope.Domain.Entities.Audit;
using EduScope.Domain.Entities.Quality;
using EduScope.Domain.Enums;
using EduScope.Infrastructure.Persistence;
using EduScope.Infrastructure.Services.Notifications;
using Microsoft.EntityFrameworkCore;

namespace EduScope.Infrastructure.Services;

public class CorrectiveActionService : ICorrectiveActionService
{
    private const int MaxTitleLength = 250;
    private const int MaxTextLength = 2000;
    private const int DueSoonDaysThreshold = 3;

    private readonly EduScopeDbContext _context;
    private readonly ICurrentTenantContext _tenantContext;
    private readonly IFileStorageService _fileStorageService;
    private readonly INotificationDispatcher? _notificationDispatcher;

    public CorrectiveActionService(
        EduScopeDbContext context,
        ICurrentTenantContext tenantContext,
        IFileStorageService fileStorageService,
        INotificationDispatcher? notificationDispatcher = null)
    {
        _context = context;
        _tenantContext = tenantContext;
        _fileStorageService = fileStorageService;
        _notificationDispatcher = notificationDispatcher;
    }

    public async Task<CorrectiveActionBoardDto> GetBoardAsync(
        CorrectiveActionFilter? filter = null,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
            return new CorrectiveActionBoardDto();

        bool isSupervisor = IsSupervisoryActor();
        bool isOversight = IsReadOnlyOversightActor();

        var query = BuildVisibleActionsQuery(currentUserId, isSupervisor || isOversight);

        if (filter?.BranchId.HasValue == true)
            query = query.Where(a => a.BranchId == filter.BranchId.Value);

        if (filter?.AssignedToUserId.HasValue == true)
            query = query.Where(a => a.AssignedToUserId == filter.AssignedToUserId.Value);

        if (filter?.AssessmentInstanceId.HasValue == true)
            query = query.Where(a => a.AssessmentInstanceId == filter.AssessmentInstanceId.Value);

        if (!string.IsNullOrWhiteSpace(filter?.Priority) &&
            Enum.TryParse<ActionPriority>(filter.Priority.Trim(), true, out var parsedPriority))
        {
            query = query.Where(a => a.Priority == parsedPriority);
        }

        var actions = await query
            .OrderBy(a => a.DueDate)
            .ThenByDescending(a => a.Priority)
            .ToListAsync(ct);

        var summaries = await MapSummariesAsync(actions, currentUserId, ct);

        // Compute authoritative counts before status tab filtering
        var board = new CorrectiveActionBoardDto
        {
            TotalCount = summaries.Count,
            OpenCount = summaries.Count(s => s.Status == nameof(ActionStatus.Open)),
            InProgressCount = summaries.Count(s => s.Status == nameof(ActionStatus.InProgress)),
            DueSoonCount = summaries.Count(s => s.IsDueSoon),
            OverdueCount = summaries.Count(s => s.IsOverdue),
            AwaitingVerificationCount = summaries.Count(s => s.Status == nameof(ActionStatus.UnderReview)),
            ReturnedCount = summaries.Count(s => s.Status == nameof(ActionStatus.ReturnedForWork)),
            CompletedCount = summaries.Count(s => s.Status == nameof(ActionStatus.Closed) || s.Status == nameof(ActionStatus.Resolved)),
            CanCreate = isSupervisor,
            IsSupervisorView = isSupervisor || isOversight,
            IsReadOnlyOversight = !isSupervisor && isOversight
        };

        IEnumerable<CorrectiveActionSummaryDto> filtered = summaries;

        var statusFilter = filter?.Status?.Trim().ToLowerInvariant();
        filtered = statusFilter switch
        {
            "assigned_to_me" or "my" => filtered.Where(s => s.IsAssignedToCurrentUser),
            "open" => filtered.Where(s => s.Status == nameof(ActionStatus.Open)),
            "in_progress" or "inprogress" => filtered.Where(s => s.Status == nameof(ActionStatus.InProgress)),
            "awaiting_verification" or "pending_verification" or "underreview" => filtered.Where(s => s.Status == nameof(ActionStatus.UnderReview)),
            "returned" or "returned_for_work" => filtered.Where(s => s.Status == nameof(ActionStatus.ReturnedForWork)),
            "overdue" => filtered.Where(s => s.IsOverdue),
            "due_soon" => filtered.Where(s => s.IsDueSoon),
            "closed" or "completed" => filtered.Where(s => s.Status == nameof(ActionStatus.Closed) || s.Status == nameof(ActionStatus.Resolved)),
            "cancelled" => filtered.Where(s => s.Status == nameof(ActionStatus.Cancelled)),
            _ => filtered
        };

        if (!string.IsNullOrWhiteSpace(filter?.Search))
        {
            var term = filter.Search.Trim();
            filtered = filtered.Where(s =>
                s.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.Description.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.AssignedToName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                s.CreatedByName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (s.SourceAssessmentTitle?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                s.BranchName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        filtered = filter?.SortBy?.Trim().ToLowerInvariant() switch
        {
            "priority" => filtered.OrderByDescending(s => ParsePriorityRank(s.Priority)).ThenBy(s => s.DueDate),
            "updated" => filtered.OrderByDescending(s => s.LastModifiedAtUtc ?? s.CreatedAtUtc),
            "status" => filtered.OrderBy(s => s.StatusLabel).ThenBy(s => s.DueDate),
            _ => filtered.OrderBy(s => s.Status == nameof(ActionStatus.Closed) || s.Status == nameof(ActionStatus.Cancelled) ? 1 : 0)
                         .ThenBy(s => s.DueDate)
                         .ThenByDescending(s => ParsePriorityRank(s.Priority))
        };

        board.Items = filtered.ToList();
        return board;
    }

    public async Task<List<CorrectiveActionSummaryDto>> GetMyActionsAsync(
        CorrectiveActionFilter? filter = null,
        CancellationToken ct = default)
    {
        var effectiveFilter = new CorrectiveActionFilter
        {
            Status = string.IsNullOrWhiteSpace(filter?.Status) ? "assigned_to_me" : filter.Status,
            Priority = filter?.Priority,
            BranchId = filter?.BranchId,
            AssignedToUserId = _tenantContext.UserId,
            AssessmentInstanceId = filter?.AssessmentInstanceId,
            Search = filter?.Search,
            SortBy = filter?.SortBy
        };

        var board = await GetBoardAsync(effectiveFilter, ct);
        return board.Items.Where(i => i.IsAssignedToCurrentUser).ToList();
    }

    public async Task<List<CorrectiveActionSummaryDto>> GetByAssessmentInstanceAsync(
        Guid assessmentInstanceId,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
            return new List<CorrectiveActionSummaryDto>();

        var inst = await _context.AssessmentInstances
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assessmentInstanceId && !a.IsDeleted, ct);

        if (inst == null)
            return new List<CorrectiveActionSummaryDto>();

        if (!CanAccessTenant(inst.TenantId))
            return new List<CorrectiveActionSummaryDto>();

        var actions = await BuildVisibleActionsQuery(currentUserId, IsSupervisoryActor() || IsReadOnlyOversightActor())
            .Where(a => a.AssessmentInstanceId == assessmentInstanceId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .ToListAsync(ct);

        return await MapSummariesAsync(actions, currentUserId, ct);
    }

    public async Task<CorrectiveActionDetailDto?> GetDetailAsync(Guid id, CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
            return null;

        var action = await LoadActionWithNavAsync(id, asNoTracking: true, ct);
        if (action == null)
            return null;

        if (!CanViewAction(action, currentUserId))
            return null;

        return await MapDetailAsync(action, currentUserId, ct);
    }

    public async Task<List<CorrectiveActionAssigneeOptionDto>> GetEligibleAssigneesAsync(
        Guid? branchId = null,
        Guid? assessmentInstanceId = null,
        CancellationToken ct = default)
    {
        if (!IsSupervisoryActor())
            throw new UnauthorizedAccessException("Only authorized academic supervisors may view eligible assignees.");

        var tenantId = _tenantContext.TenantId;
        if (tenantId == Guid.Empty && !_tenantContext.IsPlatformAdmin)
            throw new UnauthorizedAccessException("Active tenant context is required.");

        Guid? targetBranchId = branchId;
        Guid? targetSchoolId = _tenantContext.SchoolId;

        if (assessmentInstanceId.HasValue)
        {
            var inst = await _context.AssessmentInstances
                .AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == assessmentInstanceId.Value && !a.IsDeleted, ct);
            if (inst != null && CanAccessTenant(inst.TenantId))
            {
                tenantId = inst.TenantId;
                targetSchoolId = inst.SchoolId;
                targetBranchId = inst.BranchId;
            }
        }

        if (!targetBranchId.HasValue)
            targetBranchId = _tenantContext.ActiveBranchId;

        var users = await _context.DomainUsers.IgnoreQueryFilters()
            .Include(u => u.TenantMemberships.Where(m => m.TenantId == tenantId && !m.IsDeleted))
            .Include(u => u.ScopeGrants.Where(g => g.TenantId == tenantId && g.IsActive && !g.IsDeleted))
            .Where(u => u.IsActive && !u.IsDeleted &&
                        u.TenantMemberships.Any(m => m.TenantId == tenantId && !m.IsDeleted))
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        var options = new List<CorrectiveActionAssigneeOptionDto>();
        foreach (var u in users)
        {
            var membership = u.TenantMemberships.FirstOrDefault(m => m.TenantId == tenantId && !m.IsDeleted);
            if (membership == null)
                continue;

            var primaryRole = membership.PrimaryRole;
            if (primaryRole == SystemRole.PlatformAdmin || primaryRole == SystemRole.ManagementViewer)
                continue;

            bool inScope = IsUserInTargetScope(u, primaryRole, targetSchoolId, targetBranchId);
            if (!inScope)
                continue;

            var scopeRoles = u.ScopeGrants
                .Where(g => !targetBranchId.HasValue || g.BranchId == targetBranchId.Value)
                .Select(g => g.Role.ToString())
                .Distinct()
                .ToList();

            options.Add(new CorrectiveActionAssigneeOptionDto
            {
                UserId = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                PrimaryRole = primaryRole.ToString(),
                ScopeRoles = scopeRoles,
                DisplayLabel = $"{u.FullName} ({FormatRoleDisplay(primaryRole.ToString())})"
            });
        }

        return options;
    }

    public async Task<CorrectiveActionDetailDto> CreateAsync(
        CreateCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        if (!IsSupervisoryActor())
            throw new UnauthorizedAccessException("Only authorized academic supervisors may create corrective actions.");

        if (string.IsNullOrWhiteSpace(request.Title))
            throw new ArgumentException("Action title is required.");
        if (string.IsNullOrWhiteSpace(request.Description))
            throw new ArgumentException("Action description is required.");
        if (request.Title.Trim().Length > MaxTitleLength)
            throw new ArgumentException($"Title cannot exceed {MaxTitleLength} characters.");
        if (request.Description.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Description cannot exceed {MaxTextLength} characters.");
        if (request.ExpectedOutcome != null && request.ExpectedOutcome.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Expected outcome cannot exceed {MaxTextLength} characters.");
        if (request.AssignedToUserId == Guid.Empty)
            throw new ArgumentException("Please select an assigned staff member.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        Guid tenantId = _tenantContext.TenantId;
        Guid schoolId;
        Guid branchId;
        AssessmentInstance? inst = null;

        if (request.AssessmentInstanceId.HasValue)
        {
            inst = await _context.AssessmentInstances
                .Include(a => a.TaskOccurrence)
                    .ThenInclude(t => t!.TemplateVersion)
                .FirstOrDefaultAsync(a => a.Id == request.AssessmentInstanceId.Value && !a.IsDeleted, ct);

            if (inst == null)
                throw new KeyNotFoundException($"Source assessment '{request.AssessmentInstanceId}' was not found.");

            if (!CanAccessTenant(inst.TenantId))
                throw new UnauthorizedAccessException("Cross-tenant corrective action creation is denied.");

            if (!HasSupervisoryAuthorityForScope(inst.TenantId, inst.SchoolId, inst.BranchId))
                throw new UnauthorizedAccessException("You do not have supervisory authority for this assessment's school or branch.");

            if (inst.Status != AssessmentStatus.Approved)
                throw new InvalidOperationException("Corrective actions can only be created from finally approved assessments.");

            if (request.CriterionId.HasValue)
            {
                bool criterionValid = await _context.TemplateCriteria
                    .AnyAsync(c => c.Id == request.CriterionId.Value && c.TemplateVersionId == inst.TemplateVersionId, ct);
                if (!criterionValid)
                    throw new ArgumentException("The selected rubric criterion does not belong to the source assessment.");
            }

            tenantId = inst.TenantId;
            schoolId = inst.SchoolId;
            branchId = inst.BranchId;
        }
        else
        {
            if (tenantId == Guid.Empty)
                throw new UnauthorizedAccessException("Active tenant context is required.");

            var targetBranchId = request.BranchId ?? _tenantContext.ActiveBranchId;
            if (!targetBranchId.HasValue || targetBranchId.Value == Guid.Empty)
                throw new ArgumentException("Branch is required when creating a standalone corrective action.");

            var branch = await _context.Branches.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.Id == targetBranchId.Value && b.TenantId == tenantId && !b.IsDeleted, ct);
            if (branch == null)
                throw new KeyNotFoundException("Target branch was not found in the active organization.");

            if (!HasSupervisoryAuthorityForScope(tenantId, branch.SchoolId, branch.Id))
                throw new UnauthorizedAccessException("You do not have supervisory authority for the selected branch.");

            schoolId = branch.SchoolId;
            branchId = branch.Id;
        }

        var branchEntity = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == branchId && !b.IsDeleted, ct);
        var timeZoneId = ResolveBranchTimeZone(branchEntity?.TimeZoneId);
        var localToday = SchoolDateTimeHelper.GetLocalToday(timeZoneId);

        if (request.DueDate == default || request.DueDate.Date < localToday)
            throw new ArgumentException($"Due date cannot be in the past (school local date: {localToday:yyyy-MM-dd}).");

        var assignee = await ValidateAndLoadAssigneeAsync(request.AssignedToUserId, tenantId, schoolId, branchId, ct);
        var now = DateTime.UtcNow;

        var action = new CorrectiveAction
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            AssessmentInstanceId = inst?.Id,
            CriterionId = request.CriterionId,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            ExpectedOutcome = string.IsNullOrWhiteSpace(request.ExpectedOutcome) ? null : request.ExpectedOutcome.Trim(),
            AssignedToUserId = assignee.Id,
            AssignedToName = assignee.FullName,
            CreatedByUserId = actor.UserId,
            CreatedByName = actor.FullName,
            Priority = request.Priority,
            Status = ActionStatus.Open,
            DueDate = request.DueDate.Date,
            LinkedItemReference = inst != null ? inst.TargetDisplayName : null
        };

        _context.CorrectiveActions.Add(action);

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = tenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "Created",
            PreviousStatus = null,
            NewStatus = ActionStatus.Open,
            Remarks = $"Assigned to {assignee.FullName} (Priority: {action.Priority}, Due: {action.DueDate:yyyy-MM-dd}).",
            OccurredAtUtc = now
        });

        AddAuditLog(tenantId, schoolId, branchId, actor, "CorrectiveAction.Created", action.Id, null, new
        {
            action.Title,
            action.AssignedToUserId,
            Priority = action.Priority.ToString(),
            DueDate = action.DueDate.ToString("yyyy-MM-dd"),
            action.AssessmentInstanceId
        }, now);

        if (_notificationDispatcher != null && action.AssignedToUserId != Guid.Empty)
        {
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = tenantId,
                SchoolId = schoolId,
                BranchId = branchId,
                RecipientUserIds = new[] { action.AssignedToUserId },
                Type = NotificationType.CorrectiveActionAssigned,
                Title = "New corrective action assigned",
                Message = $"A corrective action '{action.Title}' has been assigned to you.",
                RelatedEntityType = "CorrectiveAction",
                RelatedEntityId = action.Id,
                DestinationUrl = $"/corrective-actions/{action.Id}",
                EventKeyPrefix = $"ca-assigned:{action.Id:N}"
            }, ct);
        }

        await _context.SaveChangesAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> UpdateAsync(
        Guid id,
        UpdateCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, _tenantContext.UserId ?? Guid.Empty, "edit");

        if (action.Status == ActionStatus.Closed || action.Status == ActionStatus.Resolved || action.Status == ActionStatus.Cancelled)
            throw new InvalidOperationException("Closed or cancelled corrective actions cannot be edited. Reopen the action first if additional work is needed.");

        if (string.IsNullOrWhiteSpace(request.Title) || string.IsNullOrWhiteSpace(request.Description))
            throw new ArgumentException("Title and description are required.");
        if (request.Title.Trim().Length > MaxTitleLength || request.Description.Trim().Length > MaxTextLength)
            throw new ArgumentException("Title or description exceeds maximum allowed length.");
        if (request.ExpectedOutcome != null && request.ExpectedOutcome.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Expected outcome cannot exceed {MaxTextLength} characters.");

        var branchEntity = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == action.BranchId && !b.IsDeleted, ct);
        var localToday = SchoolDateTimeHelper.GetLocalToday(ResolveBranchTimeZone(branchEntity?.TimeZoneId));
        if (request.DueDate == default || (request.DueDate.Date < localToday && request.DueDate.Date != action.DueDate.Date))
            throw new ArgumentException("Due date cannot be moved to a past date.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;

        var oldPriority = action.Priority;
        var oldDueDate = action.DueDate;
        var oldTitle = action.Title;

        action.Title = request.Title.Trim();
        action.Description = request.Description.Trim();
        action.ExpectedOutcome = string.IsNullOrWhiteSpace(request.ExpectedOutcome) ? null : request.ExpectedOutcome.Trim();
        action.Priority = request.Priority;
        action.DueDate = request.DueDate.Date;

        var changes = new List<string>();
        if (oldTitle != action.Title) changes.Add("Title updated");
        if (oldPriority != action.Priority) changes.Add($"Priority: {oldPriority} -> {action.Priority}");
        if (oldDueDate.Date != action.DueDate.Date) changes.Add($"Due date: {oldDueDate:yyyy-MM-dd} -> {action.DueDate:yyyy-MM-dd}");
        var note = changes.Count > 0 ? string.Join("; ", changes) : "Action details updated.";

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.DetailsUpdated,
            Notes = note,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "DetailsUpdated",
            PreviousStatus = action.Status,
            NewStatus = action.Status,
            Remarks = note,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.Updated", action.Id,
            new { Title = oldTitle, Priority = oldPriority.ToString(), DueDate = oldDueDate.ToString("yyyy-MM-dd") },
            new { action.Title, Priority = action.Priority.ToString(), DueDate = action.DueDate.ToString("yyyy-MM-dd") }, now);

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> AssignAsync(
        Guid id,
        AssignCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, _tenantContext.UserId ?? Guid.Empty, "reassign");

        if (action.Status == ActionStatus.Closed || action.Status == ActionStatus.Resolved || action.Status == ActionStatus.Cancelled)
            throw new InvalidOperationException("Closed or cancelled corrective actions cannot be reassigned.");

        if (request.AssignedToUserId == Guid.Empty)
            throw new ArgumentException("Target staff member is required.");

        var newAssignee = await ValidateAndLoadAssigneeAsync(
            request.AssignedToUserId, action.TenantId, action.SchoolId, action.BranchId, ct);

        if (action.AssignedToUserId == newAssignee.Id)
            return (await GetDetailAsync(action.Id, ct))!;

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prevAssigneeId = action.AssignedToUserId;
        var prevAssigneeName = action.AssignedToName;

        action.AssignedToUserId = newAssignee.Id;
        action.AssignedToName = newAssignee.FullName;

        var reason = string.IsNullOrWhiteSpace(request.Reason)
            ? $"Reassigned from {prevAssigneeName} to {newAssignee.FullName}."
            : $"Reassigned from {prevAssigneeName} to {newAssignee.FullName}. Reason: {request.Reason.Trim()}";

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.Reassigned,
            Notes = reason,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "Reassigned",
            PreviousStatus = action.Status,
            NewStatus = action.Status,
            Remarks = reason,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.Reassigned", action.Id,
            new { AssignedToUserId = prevAssigneeId, AssignedToName = prevAssigneeName },
            new { action.AssignedToUserId, action.AssignedToName, request.Reason }, now);

        if (_notificationDispatcher != null && newAssignee.Id != Guid.Empty)
        {
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = action.TenantId,
                SchoolId = action.SchoolId,
                BranchId = action.BranchId,
                RecipientUserIds = new[] { newAssignee.Id },
                Type = NotificationType.CorrectiveActionReassigned,
                Title = "Corrective action assigned to you",
                Message = $"The corrective action '{action.Title}' has been assigned to you.",
                RelatedEntityType = "CorrectiveAction",
                RelatedEntityId = action.Id,
                DestinationUrl = $"/corrective-actions/{action.Id}",
                EventKeyPrefix = $"ca-reassigned:{action.Id:N}:{newAssignee.Id:N}:{Guid.NewGuid():N}"
            }, ct);
        }

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> StartWorkAsync(Guid id, string actorEmail, CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var action = await LoadActionForMutationAsync(id, ct);

        if (!CanViewAction(action, currentUserId))
            throw new KeyNotFoundException($"Corrective action '{id}' was not found.");

        if (action.AssignedToUserId != currentUserId)
            throw new UnauthorizedAccessException("Only the assigned person can start work on this corrective action.");

        if (action.Status == ActionStatus.InProgress)
            return (await GetDetailAsync(action.Id, ct))!;

        if (action.Status != ActionStatus.Open && action.Status != ActionStatus.ReturnedForWork)
            throw new InvalidOperationException($"Cannot start work when status is '{GetStatusLabel(action.Status)}'.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;
        action.Status = ActionStatus.InProgress;

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "Started",
            PreviousStatus = prev,
            NewStatus = ActionStatus.InProgress,
            Remarks = "Work started by assignee.",
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.Started", action.Id,
            new { Status = prev.ToString() }, new { Status = ActionStatus.InProgress.ToString() }, now);

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> AddUpdateAsync(
        Guid id,
        AddCorrectiveActionUpdateRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var action = await LoadActionForMutationAsync(id, ct);

        if (!CanViewAction(action, currentUserId))
            throw new KeyNotFoundException($"Corrective action '{id}' was not found.");

        bool isAssignee = action.AssignedToUserId == currentUserId;
        bool isSupervisor = HasSupervisoryAuthorityForScope(action.TenantId, action.SchoolId, action.BranchId);
        if (!isAssignee && !isSupervisor)
            throw new UnauthorizedAccessException("You are not authorized to post updates to this corrective action.");

        if (action.Status == ActionStatus.Closed || action.Status == ActionStatus.Resolved || action.Status == ActionStatus.Cancelled)
            throw new InvalidOperationException("Cannot add updates to a closed or cancelled corrective action.");

        // P63-01 & P63-02: Assignee restrictions take precedence even if the assignee is also a supervisor.
        // Once submitted (UnderReview), assignee work and evidence are strictly locked until returned or reopened.
        if (isAssignee && action.Status == ActionStatus.UnderReview)
            throw new InvalidOperationException("Submitted work is locked while awaiting verification. Progress updates and evidence cannot be added until a supervisor returns the action for more work.");

        if (!isAssignee && request.EvidenceFileId.HasValue)
            throw new ArgumentException("Supervisors cannot attach or replace assignee work evidence via supervisor comments.");

        if (string.IsNullOrWhiteSpace(request.Notes) && !request.EvidenceFileId.HasValue)
            throw new ArgumentException(isAssignee
                ? "Please enter progress notes or attach an evidence file."
                : "Please enter a supervisor comment.");

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Notes cannot exceed {MaxTextLength} characters.");

        var evidence = isAssignee
            ? await ValidateEvidenceFileAsync(request.EvidenceFileId, action.TenantId, ct)
            : null;
        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;

        if (isAssignee && action.Status == ActionStatus.Open)
        {
            action.Status = ActionStatus.InProgress;
        }

        var notes = string.IsNullOrWhiteSpace(request.Notes)
            ? $"Attached evidence: {evidence?.OriginalFileName}"
            : request.Notes.Trim();

        var updateType = !isAssignee
            ? CorrectiveActionUpdateType.SupervisorComment
            : (evidence != null && string.IsNullOrWhiteSpace(request.Notes)
                ? CorrectiveActionUpdateType.EvidenceAdded
                : CorrectiveActionUpdateType.ProgressNote);

        var eventType = !isAssignee ? "SupervisorComment" : "ProgressUpdated";
        var auditAction = !isAssignee ? "CorrectiveAction.SupervisorComment" : "CorrectiveAction.ProgressUpdated";

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = updateType,
            Notes = notes,
            EvidenceFileId = evidence?.Id,
            EvidenceFileName = evidence?.OriginalFileName,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = eventType,
            PreviousStatus = prev,
            NewStatus = action.Status,
            Remarks = notes,
            EvidenceFileId = evidence?.Id,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, auditAction, action.Id,
            new { Status = prev.ToString() },
            new { Status = action.Status.ToString(), UpdateType = updateType.ToString(), Notes = notes, EvidenceFileId = evidence?.Id }, now);

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> SubmitForVerificationAsync(
        Guid id,
        SubmitCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var action = await LoadActionForMutationAsync(id, ct);

        if (!CanViewAction(action, currentUserId))
            throw new KeyNotFoundException($"Corrective action '{id}' was not found.");

        if (action.AssignedToUserId != currentUserId)
            throw new UnauthorizedAccessException("Only the assigned person can submit this corrective action for verification.");

        if (action.Status == ActionStatus.UnderReview)
            throw new InvalidOperationException("This corrective action has already been submitted and is awaiting verification.");

        if (action.Status != ActionStatus.Open && action.Status != ActionStatus.InProgress && action.Status != ActionStatus.ReturnedForWork)
            throw new InvalidOperationException($"Cannot submit for verification from status '{GetStatusLabel(action.Status)}'.");

        if (!string.IsNullOrWhiteSpace(request.Notes) && request.Notes.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Submission notes cannot exceed {MaxTextLength} characters.");

        var evidence = await ValidateEvidenceFileAsync(request.EvidenceFileId, action.TenantId, ct);
        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;

        action.Status = ActionStatus.UnderReview;
        action.SubmittedForVerificationAtUtc = now;

        var notes = string.IsNullOrWhiteSpace(request.Notes)
            ? "Submitted completed work for supervisor verification."
            : request.Notes.Trim();

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.SubmittedForVerification,
            Notes = notes,
            EvidenceFileId = evidence?.Id,
            EvidenceFileName = evidence?.OriginalFileName,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "SubmittedForVerification",
            PreviousStatus = prev,
            NewStatus = ActionStatus.UnderReview,
            Remarks = notes,
            EvidenceFileId = evidence?.Id,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.SubmittedForVerification", action.Id,
            new { Status = prev.ToString() },
            new { Status = ActionStatus.UnderReview.ToString(), Notes = notes, EvidenceFileId = evidence?.Id }, now);

        if (_notificationDispatcher != null)
        {
            var supervisors = await NotificationRecipientResolver.ResolveCorrectiveActionSupervisorsAsync(_context, action, actor.UserId, ct);
            if (supervisors.Count > 0)
            {
                await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
                {
                    TenantId = action.TenantId,
                    SchoolId = action.SchoolId,
                    BranchId = action.BranchId,
                    RecipientUserIds = supervisors,
                    Type = NotificationType.CorrectiveActionSubmitted,
                    Title = "Corrective action awaiting verification",
                    Message = $"'{action.Title}' has been submitted for verification.",
                    RelatedEntityType = "CorrectiveAction",
                    RelatedEntityId = action.Id,
                    DestinationUrl = $"/corrective-actions/{action.Id}",
                    EventKeyPrefix = $"ca-submitted:{action.Id:N}:{now:yyyyMMddHHmmss}"
                }, ct);
            }
        }

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> VerifyAndCloseAsync(
        Guid id,
        VerifyCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, currentUserId, "verify and close");

        var (submitterId, _, _) = GetCurrentAttemptSubmitter(action);
        if (submitterId.HasValue && submitterId.Value == currentUserId)
            throw new UnauthorizedAccessException("You cannot verify and close work that you submitted.");

        if (action.Status == ActionStatus.Closed)
            throw new InvalidOperationException("This corrective action has already been verified and closed.");

        if (action.Status != ActionStatus.UnderReview)
            throw new InvalidOperationException("Only actions awaiting verification can be verified and closed.");

        if (!string.IsNullOrWhiteSpace(request.Remarks) && request.Remarks.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Closure remarks cannot exceed {MaxTextLength} characters.");

        var branchEntity = await _context.Branches.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == action.BranchId && !b.IsDeleted, ct);
        var localToday = SchoolDateTimeHelper.GetLocalToday(ResolveBranchTimeZone(branchEntity?.TimeZoneId));

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;

        action.Status = ActionStatus.Closed;
        action.VerifiedAtUtc = now;
        action.VerifiedByUserId = actor.UserId;
        action.VerifiedByName = actor.FullName;
        action.ResolvedAtUtc ??= now;
        action.ClosedAtUtc = now;
        action.ClosedByUserId = actor.UserId;
        action.ClosureRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        action.WasClosedLate = localToday > action.DueDate.Date;

        var note = string.IsNullOrWhiteSpace(action.ClosureRemarks)
            ? "Completion verified and closed."
            : $"Completion verified and closed. Remarks: {action.ClosureRemarks}";

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.VerifiedAndClosed,
            Notes = note,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "VerifiedAndClosed",
            PreviousStatus = prev,
            NewStatus = ActionStatus.Closed,
            Remarks = note,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.VerifiedAndClosed", action.Id,
            new { Status = prev.ToString() },
            new { Status = ActionStatus.Closed.ToString(), action.WasClosedLate, action.ClosureRemarks }, now);

        if (_notificationDispatcher != null && action.AssignedToUserId != Guid.Empty)
        {
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = action.TenantId,
                SchoolId = action.SchoolId,
                BranchId = action.BranchId,
                RecipientUserIds = new[] { action.AssignedToUserId },
                Type = NotificationType.CorrectiveActionVerified,
                Title = "Corrective action verified and closed",
                Message = $"'{action.Title}' has been verified and closed.",
                RelatedEntityType = "CorrectiveAction",
                RelatedEntityId = action.Id,
                DestinationUrl = $"/corrective-actions/{action.Id}",
                EventKeyPrefix = $"ca-verified:{action.Id:N}:{now:yyyyMMddHHmmss}"
            }, ct);
        }

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> ReturnForWorkAsync(
        Guid id,
        ReturnCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, currentUserId, "return");

        var (submitterId, _, _) = GetCurrentAttemptSubmitter(action);
        if (submitterId.HasValue && submitterId.Value == currentUserId)
            throw new UnauthorizedAccessException("You cannot return work that you submitted.");

        if (action.Status != ActionStatus.UnderReview)
            throw new InvalidOperationException("Only actions awaiting verification can be returned for more work.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("A reason is mandatory when returning a corrective action for more work.");

        if (request.Reason.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Return reason cannot exceed {MaxTextLength} characters.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;
        var reason = request.Reason.Trim();

        action.Status = ActionStatus.ReturnedForWork;
        action.LastReturnReason = reason;

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.ReturnedForWork,
            Notes = reason,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "ReturnedForWork",
            PreviousStatus = prev,
            NewStatus = ActionStatus.ReturnedForWork,
            Remarks = reason,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.ReturnedForWork", action.Id,
            new { Status = prev.ToString() },
            new { Status = ActionStatus.ReturnedForWork.ToString(), Reason = reason }, now);

        if (_notificationDispatcher != null && action.AssignedToUserId != Guid.Empty)
        {
            await _notificationDispatcher.EnqueueAsync(new NotificationDispatchRequest
            {
                TenantId = action.TenantId,
                SchoolId = action.SchoolId,
                BranchId = action.BranchId,
                RecipientUserIds = new[] { action.AssignedToUserId },
                Type = NotificationType.CorrectiveActionReturned,
                Title = "Corrective action returned for more work",
                Message = $"'{action.Title}' has been returned for additional work.",
                RelatedEntityType = "CorrectiveAction",
                RelatedEntityId = action.Id,
                DestinationUrl = $"/corrective-actions/{action.Id}",
                EventKeyPrefix = $"ca-returned:{action.Id:N}:{now:yyyyMMddHHmmss}"
            }, ct);
        }

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> ReopenAsync(
        Guid id,
        ReopenCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, _tenantContext.UserId ?? Guid.Empty, "reopen");

        if (action.Status != ActionStatus.Closed && action.Status != ActionStatus.Resolved)
            throw new InvalidOperationException("Only closed corrective actions can be reopened.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("A reason is mandatory when reopening a closed corrective action.");

        if (request.Reason.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Reopen reason cannot exceed {MaxTextLength} characters.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;
        var reason = request.Reason.Trim();

        action.Status = ActionStatus.InProgress;
        action.LastReturnReason = reason;

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.Reopened,
            Notes = reason,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "Reopened",
            PreviousStatus = prev,
            NewStatus = ActionStatus.InProgress,
            Remarks = reason,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.Reopened", action.Id,
            new { Status = prev.ToString() },
            new { Status = ActionStatus.InProgress.ToString(), Reason = reason }, now);

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<CorrectiveActionDetailDto> CancelAsync(
        Guid id,
        CancelCorrectiveActionRequest request,
        string actorEmail,
        CancellationToken ct = default)
    {
        var action = await LoadActionForMutationAsync(id, ct);
        EnsureNonAssigneeSupervisoryAuthority(action, _tenantContext.UserId ?? Guid.Empty, "cancel");

        if (action.Status == ActionStatus.Closed || action.Status == ActionStatus.Resolved || action.Status == ActionStatus.Cancelled)
            throw new InvalidOperationException("Closed or already cancelled corrective actions cannot be cancelled.");

        if (string.IsNullOrWhiteSpace(request.Reason))
            throw new ArgumentException("A reason is mandatory when cancelling a corrective action.");

        if (request.Reason.Trim().Length > MaxTextLength)
            throw new ArgumentException($"Cancellation reason cannot exceed {MaxTextLength} characters.");

        var actor = await ResolveActorAsync(actorEmail, ct);
        var now = DateTime.UtcNow;
        var prev = action.Status;
        var reason = request.Reason.Trim();

        action.Status = ActionStatus.Cancelled;
        action.ClosedAtUtc = now;
        action.ClosedByUserId = actor.UserId;
        action.ClosureRemarks = reason;

        _context.CorrectiveActionUpdates.Add(new CorrectiveActionUpdate
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            AuthorUserId = actor.UserId,
            AuthorName = actor.FullName,
            AuthorRole = actor.RoleDisplay,
            UpdateType = CorrectiveActionUpdateType.Cancelled,
            Notes = reason,
            CreatedAtUtc = now
        });

        _context.CorrectiveActionHistories.Add(new CorrectiveActionHistory
        {
            TenantId = action.TenantId,
            CorrectiveActionId = action.Id,
            ActorUserId = actor.UserId,
            ActorName = actor.FullName,
            ActorRole = actor.RoleDisplay,
            EventType = "Cancelled",
            PreviousStatus = prev,
            NewStatus = ActionStatus.Cancelled,
            Remarks = reason,
            OccurredAtUtc = now
        });

        AddAuditLog(action.TenantId, action.SchoolId, action.BranchId, actor, "CorrectiveAction.Cancelled", action.Id,
            new { Status = prev.ToString() },
            new { Status = ActionStatus.Cancelled.ToString(), Reason = reason }, now);

        await SaveWithConcurrencyCheckAsync(ct);
        return (await GetDetailAsync(action.Id, ct))!;
    }

    public async Task<(Stream stream, string contentType, string fileName)?> GetEvidenceFileAsync(
        Guid correctiveActionId,
        Guid fileId,
        CancellationToken ct = default)
    {
        var currentUserId = _tenantContext.UserId ?? Guid.Empty;
        if (currentUserId == Guid.Empty)
            return null;

        var action = await _context.CorrectiveActions
            .AsNoTracking()
            .Include(a => a.AssessmentInstance)
            .Include(a => a.Updates)
            .FirstOrDefaultAsync(a => a.Id == correctiveActionId && !a.IsDeleted, ct);

        if (action == null || !CanViewAction(action, currentUserId))
            return null;

        bool isLinkedToAction = action.Updates.Any(u => u.EvidenceFileId == fileId);
        if (!isLinkedToAction)
            return null;

        return await _fileStorageService.GetAuthorizedFileAsync(fileId, ct);
    }

    private IQueryable<CorrectiveAction> BuildVisibleActionsQuery(Guid currentUserId, bool isSupervisorOrOversight)
    {
        var query = _context.CorrectiveActions
            .AsNoTracking()
            .Include(a => a.AssessmentInstance)
                .ThenInclude(i => i!.TaskOccurrence)
                    .ThenInclude(t => t!.TemplateVersion)
                        .ThenInclude(v => v!.Template)
            .Include(a => a.Criterion)
            .Include(a => a.Updates)
            .Include(a => a.History)
            .Where(a => !a.IsDeleted);

        if (!_tenantContext.IsPlatformAdmin && _tenantContext.TenantId != Guid.Empty)
        {
            query = query.Where(a => a.TenantId == _tenantContext.TenantId);
        }

        if (isSupervisorOrOversight)
        {
            if (_tenantContext.IsPlatformAdmin || _tenantContext.HasRole(SystemRole.Owner))
            {
                return query;
            }

            if (_tenantContext.HasRole(SystemRole.Principal) || _tenantContext.HasRole(SystemRole.AcademicHead))
            {
                if (_tenantContext.SchoolId.HasValue)
                    query = query.Where(a => a.SchoolId == _tenantContext.SchoolId.Value);
                return query;
            }

            if (_tenantContext.ActiveBranchId.HasValue)
            {
                query = query.Where(a => a.BranchId == _tenantContext.ActiveBranchId.Value || a.AssignedToUserId == currentUserId);
            }

            return query;
        }

        // Non-supervisory roles (Teacher, Coordinator): strictly own assigned actions,
        // and NEVER expose teacher-observation actions prior to parent observation release.
        return query.Where(a =>
            a.AssignedToUserId == currentUserId &&
            (a.AssessmentInstanceId == null ||
             a.AssessmentInstance!.TargetType != AssessmentTargetType.Teacher ||
             a.AssessmentInstance!.TargetId != currentUserId ||
             a.AssessmentInstance!.IsReleased));
    }

    private bool CanViewAction(CorrectiveAction action, Guid currentUserId)
    {
        if (!CanAccessTenant(action.TenantId))
            return false;

        bool isAssignee = action.AssignedToUserId == currentUserId;
        bool isSupOrOversight = HasSupervisoryOrOversightAuthority(action.TenantId, action.SchoolId, action.BranchId);

        if (!isAssignee && !isSupOrOversight)
            return false;

        // Release privacy: even if the user is a Teacher, do not leak unreleased teacher observation details
        if (isAssignee && !isSupOrOversight &&
            action.AssessmentInstance != null &&
            action.AssessmentInstance.TargetType == AssessmentTargetType.Teacher &&
            action.AssessmentInstance.TargetId == currentUserId &&
            !action.AssessmentInstance.IsReleased)
        {
            return false;
        }

        return true;
    }

    private bool IsSupervisoryActor()
    {
        return _tenantContext.HasRole(SystemRole.Principal) ||
               _tenantContext.HasRole(SystemRole.AcademicHead) ||
               _tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
               _tenantContext.HasRole(SystemRole.HOD);
    }

    private bool IsReadOnlyOversightActor()
    {
        return _tenantContext.IsPlatformAdmin ||
               _tenantContext.HasRole(SystemRole.Owner) ||
               _tenantContext.HasRole(SystemRole.SchoolAdmin);
    }

    private bool CanAccessTenant(Guid tenantId)
    {
        if (_tenantContext.IsPlatformAdmin)
            return _tenantContext.TenantId == Guid.Empty || _tenantContext.TenantId == tenantId;

        return _tenantContext.TenantId != Guid.Empty && _tenantContext.TenantId == tenantId;
    }

    private bool HasSupervisoryAuthorityForScope(Guid tenantId, Guid schoolId, Guid branchId)
    {
        if (!CanAccessTenant(tenantId))
            return false;

        if ((_tenantContext.HasRole(SystemRole.Principal) ||
             _tenantContext.HasRole(SystemRole.AcademicHead)) &&
            (!_tenantContext.SchoolId.HasValue || _tenantContext.SchoolId.Value == schoolId))
        {
            return true;
        }

        if ((_tenantContext.HasRole(SystemRole.SeniorCoordinator) ||
             _tenantContext.HasRole(SystemRole.HOD)) &&
            (!_tenantContext.ActiveBranchId.HasValue || _tenantContext.ActiveBranchId.Value == branchId))
        {
            return true;
        }

        return false;
    }

    private bool HasSupervisoryOrOversightAuthority(Guid tenantId, Guid schoolId, Guid branchId)
    {
        if (!CanAccessTenant(tenantId))
            return false;

        if (HasSupervisoryAuthorityForScope(tenantId, schoolId, branchId))
            return true;

        if (_tenantContext.IsPlatformAdmin || _tenantContext.HasRole(SystemRole.Owner))
            return true;

        if (_tenantContext.HasRole(SystemRole.SchoolAdmin) &&
            (!_tenantContext.ActiveBranchId.HasValue || _tenantContext.ActiveBranchId.Value == branchId))
            return true;

        return false;
    }

    private void EnsureSupervisoryAuthority(CorrectiveAction action)
    {
        if (!HasSupervisoryAuthorityForScope(action.TenantId, action.SchoolId, action.BranchId))
            throw new UnauthorizedAccessException("You do not have supervisory authority to manage this corrective action.");
    }

    private void EnsureNonAssigneeSupervisoryAuthority(CorrectiveAction action, Guid currentUserId, string operation)
    {
        EnsureSupervisoryAuthority(action);
        if (action.AssignedToUserId == currentUserId)
            throw new UnauthorizedAccessException($"You cannot {operation} a corrective action assigned to yourself. Another authorized academic supervisor must perform this action.");
    }

    private static (Guid? UserId, string? Name, int AttemptNumber) GetCurrentAttemptSubmitter(CorrectiveAction action)
    {
        var submissions = action.History
            .Where(h => h.EventType == "SubmittedForVerification")
            .OrderByDescending(h => h.OccurredAtUtc)
            .ToList();

        if (submissions.Count == 0)
            return (null, null, 0);

        var latest = submissions[0];
        return (latest.ActorUserId, latest.ActorName, submissions.Count);
    }

    private async Task<CorrectiveAction> LoadActionForMutationAsync(Guid id, CancellationToken ct)
    {
        var action = await _context.CorrectiveActions
            .Include(a => a.AssessmentInstance)
            .Include(a => a.History)
            .FirstOrDefaultAsync(a => a.Id == id && !a.IsDeleted, ct);

        if (action == null || !CanAccessTenant(action.TenantId))
            throw new KeyNotFoundException($"Corrective action '{id}' was not found.");

        return action;
    }

    private async Task<CorrectiveAction?> LoadActionWithNavAsync(Guid id, bool asNoTracking, CancellationToken ct)
    {
        var query = _context.CorrectiveActions
            .Include(a => a.AssessmentInstance)
                .ThenInclude(i => i!.TaskOccurrence)
                    .ThenInclude(t => t!.TemplateVersion)
                        .ThenInclude(v => v!.Template)
            .Include(a => a.Criterion)
            .Include(a => a.Updates)
            .Include(a => a.History)
            .Where(a => a.Id == id && !a.IsDeleted);

        if (asNoTracking)
            query = query.AsNoTracking();

        return await query.FirstOrDefaultAsync(ct);
    }

    private async Task<Domain.Entities.Identity.User> ValidateAndLoadAssigneeAsync(
        Guid userId,
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        CancellationToken ct)
    {
        var user = await _context.DomainUsers.IgnoreQueryFilters()
            .Include(u => u.TenantMemberships.Where(m => m.TenantId == tenantId && !m.IsDeleted))
            .Include(u => u.ScopeGrants.Where(g => g.TenantId == tenantId && g.IsActive && !g.IsDeleted))
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, ct);

        if (user == null)
            throw new KeyNotFoundException("Selected assignee was not found.");

        if (!user.IsActive)
            throw new InvalidOperationException("Cannot assign a corrective action to an inactive staff member.");

        var membership = user.TenantMemberships.FirstOrDefault(m => m.TenantId == tenantId && !m.IsDeleted);
        if (membership == null)
            throw new UnauthorizedAccessException("Cannot assign a corrective action to a user outside this organization.");

        if (!IsUserInTargetScope(user, membership.PrimaryRole, schoolId, branchId))
            throw new UnauthorizedAccessException("The selected staff member is not authorized within this school/branch scope.");

        return user;
    }

    private static bool IsUserInTargetScope(
        Domain.Entities.Identity.User user,
        SystemRole primaryRole,
        Guid? targetSchoolId,
        Guid? targetBranchId)
    {
        if (primaryRole == SystemRole.Owner)
            return true;

        if (primaryRole == SystemRole.Principal || primaryRole == SystemRole.AcademicHead)
        {
            if (!targetSchoolId.HasValue)
                return true;

            if (user.ScopeGrants.Count == 0 || user.ScopeGrants.Any(g => g.IsActive && !g.IsDeleted && g.SchoolId == targetSchoolId.Value))
                return true;
        }

        if (!targetBranchId.HasValue)
            return !targetSchoolId.HasValue || user.ScopeGrants.Any(g => g.IsActive && !g.IsDeleted && g.SchoolId == targetSchoolId.Value);

        return user.ScopeGrants.Any(g => g.IsActive && !g.IsDeleted && g.BranchId == targetBranchId.Value);
    }

    private async Task<Domain.Entities.Storage.FileAttachment?> ValidateEvidenceFileAsync(
        Guid? fileId,
        Guid tenantId,
        CancellationToken ct)
    {
        if (!fileId.HasValue || fileId.Value == Guid.Empty)
            return null;

        var file = await _context.FileAttachments.IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.Id == fileId.Value && f.TenantId == tenantId && !f.IsDeleted, ct);

        if (file == null)
            throw new InvalidOperationException("The referenced evidence file was not found or belongs to another organization.");

        if (file.ParentEntityId.HasValue && file.ParentEntityId.Value != Guid.Empty &&
            !string.IsNullOrWhiteSpace(file.ParentEntityType) &&
            file.ParentEntityType != "CorrectiveAction" &&
            file.ParentEntityType != "CorrectiveActionUpdate")
        {
            throw new InvalidOperationException("The referenced evidence file is already linked to another record.");
        }

        return file;
    }

    private async Task<(Guid UserId, string FullName, string Email, string RoleDisplay)> ResolveActorAsync(
        string actorEmail,
        CancellationToken ct)
    {
        var userId = _tenantContext.UserId ?? Guid.Empty;
        var user = await _context.DomainUsers.IgnoreQueryFilters()
            .Include(u => u.TenantMemberships.Where(m => !m.IsDeleted))
            .AsNoTracking()
            .FirstOrDefaultAsync(u => (userId != Guid.Empty && u.Id == userId) || u.Email == actorEmail, ct);

        var fullName = user?.FullName ?? actorEmail;
        var email = user?.Email ?? actorEmail;
        var id = user?.Id ?? userId;
        var primaryRole = user?.TenantMemberships.FirstOrDefault(m => m.TenantId == _tenantContext.TenantId)?.PrimaryRole.ToString()
                          ?? ResolveCurrentContextRoleName();
        var roleDisplay = FormatRoleDisplay(primaryRole);
        return (id, fullName, email, roleDisplay);
    }

    private string ResolveCurrentContextRoleName()
    {
        if (_tenantContext.HasRole(SystemRole.Principal)) return nameof(SystemRole.Principal);
        if (_tenantContext.HasRole(SystemRole.AcademicHead)) return nameof(SystemRole.AcademicHead);
        if (_tenantContext.HasRole(SystemRole.SeniorCoordinator)) return nameof(SystemRole.SeniorCoordinator);
        if (_tenantContext.HasRole(SystemRole.HOD)) return nameof(SystemRole.HOD);
        if (_tenantContext.HasRole(SystemRole.Coordinator)) return nameof(SystemRole.Coordinator);
        if (_tenantContext.HasRole(SystemRole.Teacher)) return nameof(SystemRole.Teacher);
        if (_tenantContext.HasRole(SystemRole.Owner)) return nameof(SystemRole.Owner);
        if (_tenantContext.HasRole(SystemRole.SchoolAdmin)) return nameof(SystemRole.SchoolAdmin);
        return "User";
    }

    private static string ResolveBranchTimeZone(string? branchTimeZoneId)
    {
        if (string.IsNullOrWhiteSpace(branchTimeZoneId) ||
            string.Equals(branchTimeZoneId.Trim(), "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return SchoolDateTimeHelper.DefaultTimeZoneId;
        }

        return branchTimeZoneId;
    }

    private async Task SaveWithConcurrencyCheckAsync(CancellationToken ct)
    {
        try
        {
            await _context.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException("This corrective action was modified concurrently. Please refresh and try again.");
        }
    }

    private void AddAuditLog(
        Guid tenantId,
        Guid schoolId,
        Guid branchId,
        (Guid UserId, string FullName, string Email, string RoleDisplay) actor,
        string actionName,
        Guid entityId,
        object? oldValues,
        object? newValues,
        DateTime timestampUtc)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            TenantId = tenantId,
            SchoolId = schoolId,
            BranchId = branchId,
            UserId = actor.UserId == Guid.Empty ? null : actor.UserId,
            UserEmail = actor.Email,
            Action = actionName,
            EntityType = nameof(CorrectiveAction),
            EntityId = entityId.ToString(),
            OldValuesJson = oldValues == null ? null : JsonSerializer.Serialize(oldValues),
            NewValuesJson = newValues == null ? null : JsonSerializer.Serialize(newValues),
            TimestampUtc = timestampUtc
        });
    }

    private async Task<List<CorrectiveActionSummaryDto>> MapSummariesAsync(
        List<CorrectiveAction> actions,
        Guid currentUserId,
        CancellationToken ct)
    {
        if (actions.Count == 0)
            return new List<CorrectiveActionSummaryDto>();

        var schoolIds = actions.Select(a => a.SchoolId).Distinct().ToList();
        var branchIds = actions.Select(a => a.BranchId).Distinct().ToList();

        var schools = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => schoolIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, ct);

        var branches = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .Where(b => branchIds.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct);

        return actions.Select(a =>
        {
            schools.TryGetValue(a.SchoolId, out var school);
            branches.TryGetValue(a.BranchId, out var branch);
            return MapSummaryDto(a, school?.Name ?? "School", branch?.Name ?? "Campus",
                ResolveBranchTimeZone(branch?.TimeZoneId), currentUserId);
        }).ToList();
    }

    private async Task<CorrectiveActionDetailDto> MapDetailAsync(
        CorrectiveAction action,
        Guid currentUserId,
        CancellationToken ct)
    {
        var school = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == action.SchoolId, ct);
        var branch = await _context.Branches.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == action.BranchId, ct);

        var tzId = ResolveBranchTimeZone(branch?.TimeZoneId);
        var summary = MapSummaryDto(action, school?.Name ?? "School", branch?.Name ?? "Campus", tzId, currentUserId);

        var detail = new CorrectiveActionDetailDto
        {
            Id = summary.Id,
            SchoolId = summary.SchoolId,
            SchoolName = summary.SchoolName,
            BranchId = summary.BranchId,
            BranchName = summary.BranchName,
            TimeZoneId = summary.TimeZoneId,
            AssessmentInstanceId = summary.AssessmentInstanceId,
            TaskOccurrenceId = summary.TaskOccurrenceId,
            SourceAssessmentTitle = summary.SourceAssessmentTitle,
            SourceTargetType = summary.SourceTargetType,
            SourceTargetName = summary.SourceTargetName,
            CanViewSourceAssessment = summary.CanViewSourceAssessment,
            SourceAssessmentUrl = summary.SourceAssessmentUrl,
            CriterionId = summary.CriterionId,
            CriterionTitle = summary.CriterionTitle,
            Title = summary.Title,
            Description = summary.Description,
            ExpectedOutcome = summary.ExpectedOutcome,
            Priority = summary.Priority,
            Status = summary.Status,
            StatusLabel = summary.StatusLabel,
            AssignedToUserId = summary.AssignedToUserId,
            AssignedToName = summary.AssignedToName,
            CreatedByUserId = summary.CreatedByUserId,
            CreatedByName = summary.CreatedByName,
            DueDate = summary.DueDate,
            IsOverdue = summary.IsOverdue,
            IsDueSoon = summary.IsDueSoon,
            WasClosedLate = summary.WasClosedLate,
            CreatedAtUtc = summary.CreatedAtUtc,
            CreatedAtLocal = summary.CreatedAtLocal,
            LastModifiedAtUtc = summary.LastModifiedAtUtc,
            LastModifiedAtLocal = summary.LastModifiedAtLocal,
            SubmittedForVerificationAtUtc = summary.SubmittedForVerificationAtUtc,
            SubmittedForVerificationAtLocal = summary.SubmittedForVerificationAtLocal,
            VerifiedAtUtc = summary.VerifiedAtUtc,
            VerifiedAtLocal = summary.VerifiedAtLocal,
            VerifiedByName = summary.VerifiedByName,
            ClosedAtUtc = summary.ClosedAtUtc,
            ClosedAtLocal = summary.ClosedAtLocal,
            LastReturnReason = summary.LastReturnReason,
            ClosureRemarks = summary.ClosureRemarks,
            UpdatesCount = summary.UpdatesCount,
            EvidenceCount = summary.EvidenceCount,
            IsAssignedToCurrentUser = summary.IsAssignedToCurrentUser,
            IsCurrentAttemptSubmitter = summary.IsCurrentAttemptSubmitter,
            CurrentSubmissionAttempt = summary.CurrentSubmissionAttempt,
            LastSubmittedByUserId = summary.LastSubmittedByUserId,
            LastSubmittedByName = summary.LastSubmittedByName,
            CanEditDetails = summary.CanEditDetails,
            CanReassign = summary.CanReassign,
            CanStart = summary.CanStart,
            CanAddUpdate = summary.CanAddUpdate,
            CanAddAssigneeProgress = summary.CanAddAssigneeProgress,
            CanAddSupervisorComment = summary.CanAddSupervisorComment,
            CanSubmitForVerification = summary.CanSubmitForVerification,
            CanVerifyAndClose = summary.CanVerifyAndClose,
            CanReturnForWork = summary.CanReturnForWork,
            CanReopen = summary.CanReopen,
            CanCancel = summary.CanCancel
        };

        var tz = SchoolDateTimeHelper.ResolveTimeZone(tzId);
        var submissionTimestamps = action.History
            .Where(h => h.EventType == "SubmittedForVerification")
            .Select(h => h.OccurredAtUtc)
            .OrderBy(t => t)
            .ToList();

        detail.Updates = action.Updates
            .OrderByDescending(u => u.CreatedAtUtc)
            .Select(u =>
            {
                bool isSupComment = u.UpdateType == CorrectiveActionUpdateType.SupervisorComment;
                int? attemptNum = null;
                if (u.UpdateType == CorrectiveActionUpdateType.ProgressNote ||
                    u.UpdateType == CorrectiveActionUpdateType.EvidenceAdded ||
                    u.UpdateType == CorrectiveActionUpdateType.SubmittedForVerification)
                {
                    int idx = submissionTimestamps.FindIndex(t => t >= u.CreatedAtUtc);
                    attemptNum = idx >= 0 ? idx + 1 : submissionTimestamps.Count + 1;
                }

                var label = u.UpdateType == CorrectiveActionUpdateType.SupervisorComment
                    ? (action.Status == ActionStatus.UnderReview ? "Review Comment" : "Supervisor Comment")
                    : FormatUpdateTypeLabel(u.UpdateType);

                return new CorrectiveActionUpdateDto
                {
                    Id = u.Id,
                    AuthorUserId = u.AuthorUserId,
                    AuthorName = u.AuthorName,
                    AuthorRole = u.AuthorRole,
                    UpdateType = u.UpdateType.ToString(),
                    UpdateTypeLabel = label,
                    IsSupervisorComment = isSupComment,
                    SubmissionAttemptNumber = attemptNum,
                    Notes = u.Notes,
                    EvidenceFileId = u.EvidenceFileId,
                    EvidenceFileName = u.EvidenceFileName,
                    EvidenceDownloadUrl = u.EvidenceFileId.HasValue
                        ? $"/corrective-actions/{action.Id}/evidence/{u.EvidenceFileId.Value}"
                        : null,
                    CreatedAtUtc = u.CreatedAtUtc,
                    CreatedAtLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(u.CreatedAtUtc, DateTimeKind.Utc), tz)
                };
            }).ToList();

        detail.EvidenceFiles = action.Updates
            .Where(u => u.EvidenceFileId.HasValue)
            .OrderByDescending(u => u.CreatedAtUtc)
            .Select(u => new CorrectiveActionEvidenceDto
            {
                FileId = u.EvidenceFileId!.Value,
                FileName = u.EvidenceFileName ?? "Evidence File",
                DownloadUrl = $"/corrective-actions/{action.Id}/evidence/{u.EvidenceFileId!.Value}",
                UploadedByName = u.AuthorName,
                UploadedAtUtc = u.CreatedAtUtc,
                UploadedAtLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(u.CreatedAtUtc, DateTimeKind.Utc), tz),
                Notes = u.Notes
            }).ToList();

        detail.History = action.History
            .OrderByDescending(h => h.OccurredAtUtc)
            .Select(h => new CorrectiveActionHistoryDto
            {
                Id = h.Id,
                ActorUserId = h.ActorUserId,
                ActorName = h.ActorName,
                ActorRole = h.ActorRole,
                EventType = h.EventType,
                EventLabel = FormatEventLabel(h.EventType),
                PreviousStatus = h.PreviousStatus?.ToString(),
                PreviousStatusLabel = h.PreviousStatus.HasValue ? GetStatusLabel(h.PreviousStatus.Value) : null,
                NewStatus = h.NewStatus.ToString(),
                NewStatusLabel = GetStatusLabel(h.NewStatus),
                Remarks = h.Remarks,
                EvidenceFileId = h.EvidenceFileId,
                OccurredAtUtc = h.OccurredAtUtc,
                OccurredAtLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(h.OccurredAtUtc, DateTimeKind.Utc), tz)
            }).ToList();

        return detail;
    }

    private CorrectiveActionSummaryDto MapSummaryDto(
        CorrectiveAction a,
        string schoolName,
        string branchName,
        string timeZoneId,
        Guid currentUserId)
    {
        var tz = SchoolDateTimeHelper.ResolveTimeZone(timeZoneId);
        var localToday = SchoolDateTimeHelper.GetLocalToday(timeZoneId);
        bool isTerminal = a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved || a.Status == ActionStatus.Cancelled;
        bool isOverdue = !isTerminal && a.DueDate.Date < localToday;
        bool isDueSoon = !isTerminal && !isOverdue && a.DueDate.Date <= localToday.AddDays(DueSoonDaysThreshold);

        bool isAssignee = a.AssignedToUserId == currentUserId;
        bool isSupervisor = HasSupervisoryAuthorityForScope(a.TenantId, a.SchoolId, a.BranchId);
        bool isOversight = HasSupervisoryOrOversightAuthority(a.TenantId, a.SchoolId, a.BranchId);
        var (lastSubmitterId, lastSubmitterName, submissionAttempt) = GetCurrentAttemptSubmitter(a);
        bool isCurrentAttemptSubmitter = lastSubmitterId.HasValue && lastSubmitterId.Value == currentUserId;
        bool isEditableForAssignee = a.Status == ActionStatus.Open || a.Status == ActionStatus.InProgress || a.Status == ActionStatus.ReturnedForWork;

        string? sourceTitle = a.AssessmentInstance?.TaskOccurrence?.Title
                              ?? a.AssessmentInstance?.TaskOccurrence?.TemplateVersion?.Template?.Name
                              ?? a.LinkedItemReference;
        string? sourceTargetType = a.AssessmentInstance?.TargetType.ToString();
        string? sourceTargetName = a.AssessmentInstance?.TargetDisplayName;

        bool canViewSource = false;
        string? sourceUrl = null;
        if (a.AssessmentInstance != null)
        {
            if (a.AssessmentInstance.TargetType == AssessmentTargetType.Teacher)
            {
                bool teacherReleasedView = a.AssessmentInstance.TargetId == currentUserId && a.AssessmentInstance.IsReleased;
                if (teacherReleasedView && !isOversight)
                {
                    canViewSource = true;
                    sourceUrl = $"/observations/{a.AssessmentInstance.Id}";
                }
                else if (isOversight)
                {
                    canViewSource = true;
                    sourceUrl = $"/observations/{a.AssessmentInstance.Id}";
                }
            }
            else if (isOversight || a.AssessmentInstance.EvaluatorUserId == currentUserId)
            {
                canViewSource = true;
                sourceUrl = $"/tasks/{a.AssessmentInstance.TaskOccurrenceId}?instanceId={a.AssessmentInstance.Id}";
            }
        }

        return new CorrectiveActionSummaryDto
        {
            Id = a.Id,
            SchoolId = a.SchoolId,
            SchoolName = schoolName,
            BranchId = a.BranchId,
            BranchName = branchName,
            TimeZoneId = timeZoneId,
            AssessmentInstanceId = a.AssessmentInstanceId,
            TaskOccurrenceId = a.AssessmentInstance?.TaskOccurrenceId,
            SourceAssessmentTitle = sourceTitle,
            SourceTargetType = sourceTargetType,
            SourceTargetName = sourceTargetName,
            CanViewSourceAssessment = canViewSource,
            SourceAssessmentUrl = sourceUrl,
            CriterionId = a.CriterionId,
            CriterionTitle = a.Criterion?.Title,
            Title = a.Title,
            Description = a.Description,
            ExpectedOutcome = a.ExpectedOutcome,
            Priority = a.Priority.ToString(),
            Status = a.Status.ToString(),
            StatusLabel = GetStatusLabel(a.Status),
            AssignedToUserId = a.AssignedToUserId,
            AssignedToName = a.AssignedToName,
            CreatedByUserId = a.CreatedByUserId,
            CreatedByName = a.CreatedByName,
            DueDate = a.DueDate.Date,
            IsOverdue = isOverdue,
            IsDueSoon = isDueSoon,
            WasClosedLate = a.WasClosedLate,
            CreatedAtUtc = a.CreatedAtUtc,
            CreatedAtLocal = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.CreatedAtUtc, DateTimeKind.Utc), tz),
            LastModifiedAtUtc = a.LastModifiedAtUtc,
            LastModifiedAtLocal = a.LastModifiedAtUtc.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.LastModifiedAtUtc.Value, DateTimeKind.Utc), tz)
                : null,
            SubmittedForVerificationAtUtc = a.SubmittedForVerificationAtUtc,
            SubmittedForVerificationAtLocal = a.SubmittedForVerificationAtUtc.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.SubmittedForVerificationAtUtc.Value, DateTimeKind.Utc), tz)
                : null,
            VerifiedAtUtc = a.VerifiedAtUtc,
            VerifiedAtLocal = a.VerifiedAtUtc.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.VerifiedAtUtc.Value, DateTimeKind.Utc), tz)
                : null,
            VerifiedByName = a.VerifiedByName,
            ClosedAtUtc = a.ClosedAtUtc,
            ClosedAtLocal = a.ClosedAtUtc.HasValue
                ? TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(a.ClosedAtUtc.Value, DateTimeKind.Utc), tz)
                : null,
            LastReturnReason = a.LastReturnReason,
            ClosureRemarks = a.ClosureRemarks,
            UpdatesCount = a.Updates.Count,
            EvidenceCount = a.Updates.Count(u => u.EvidenceFileId.HasValue),
            IsAssignedToCurrentUser = isAssignee,
            IsCurrentAttemptSubmitter = isCurrentAttemptSubmitter,
            CurrentSubmissionAttempt = submissionAttempt,
            LastSubmittedByUserId = lastSubmitterId,
            LastSubmittedByName = lastSubmitterName,
            CanEditDetails = isSupervisor && !isAssignee && !isTerminal,
            CanReassign = isSupervisor && !isAssignee && !isTerminal,
            CanStart = isAssignee && (a.Status == ActionStatus.Open || a.Status == ActionStatus.ReturnedForWork),
            CanAddAssigneeProgress = isAssignee && isEditableForAssignee,
            CanAddSupervisorComment = isSupervisor && !isAssignee && !isTerminal,
            CanAddUpdate = (isAssignee && isEditableForAssignee) || (isSupervisor && !isAssignee && !isTerminal),
            CanSubmitForVerification = isAssignee && isEditableForAssignee,
            CanVerifyAndClose = isSupervisor && !isAssignee && !isCurrentAttemptSubmitter && a.Status == ActionStatus.UnderReview,
            CanReturnForWork = isSupervisor && !isAssignee && !isCurrentAttemptSubmitter && a.Status == ActionStatus.UnderReview,
            CanReopen = isSupervisor && !isAssignee && (a.Status == ActionStatus.Closed || a.Status == ActionStatus.Resolved),
            CanCancel = isSupervisor && !isAssignee && !isTerminal
        };
    }

    private static string GetStatusLabel(ActionStatus status) => status switch
    {
        ActionStatus.Open => "Open",
        ActionStatus.InProgress => "In Progress",
        ActionStatus.UnderReview => "Awaiting Verification",
        ActionStatus.ReturnedForWork => "Returned for More Work",
        ActionStatus.Closed or ActionStatus.Resolved => "Completed",
        ActionStatus.Cancelled => "Cancelled",
        _ => status.ToString()
    };

    private static string FormatUpdateTypeLabel(CorrectiveActionUpdateType type) => type switch
    {
        CorrectiveActionUpdateType.ProgressNote => "Progress Update",
        CorrectiveActionUpdateType.EvidenceAdded => "Evidence Uploaded",
        CorrectiveActionUpdateType.SubmittedForVerification => "Submitted for Verification",
        CorrectiveActionUpdateType.ReturnedForWork => "Returned for More Work",
        CorrectiveActionUpdateType.VerifiedAndClosed => "Verified & Closed",
        CorrectiveActionUpdateType.Reopened => "Reopened",
        CorrectiveActionUpdateType.Cancelled => "Cancelled",
        CorrectiveActionUpdateType.Reassigned => "Reassigned",
        CorrectiveActionUpdateType.DetailsUpdated => "Details Updated",
        CorrectiveActionUpdateType.SupervisorComment => "Supervisor Comment",
        _ => type.ToString()
    };

    private static string FormatEventLabel(string eventType) => eventType switch
    {
        "Created" => "Action Created",
        "Reassigned" => "Reassigned",
        "Started" => "Work Started",
        "ProgressUpdated" => "Progress Updated",
        "SubmittedForVerification" => "Submitted for Verification",
        "ReturnedForWork" => "Returned for More Work",
        "VerifiedAndClosed" => "Verified & Closed",
        "Reopened" => "Reopened",
        "Cancelled" => "Cancelled",
        "DetailsUpdated" => "Details Updated",
        "SupervisorComment" => "Supervisor Comment",
        _ => eventType
    };

    private static string FormatRoleDisplay(string? role) => role switch
    {
        nameof(SystemRole.SeniorCoordinator) => "Senior Coordinator",
        nameof(SystemRole.AcademicHead) => "Academic Head",
        nameof(SystemRole.SchoolAdmin) => "School Admin",
        nameof(SystemRole.PlatformAdmin) => "Platform Admin",
        _ => role ?? string.Empty
    };

    private static int ParsePriorityRank(string priority) => priority switch
    {
        nameof(ActionPriority.Critical) => 4,
        nameof(ActionPriority.High) => 3,
        nameof(ActionPriority.Medium) => 2,
        _ => 1
    };
}
