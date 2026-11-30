using EduScope.Contracts.Staff;

namespace EduScope.Application.Interfaces;

public interface ICoordinatorScopeService
{
    Task<CoordinatorScopeSummaryDto> GetCoordinatorScopeSummaryAsync(Guid userId, Guid? branchId = null, CancellationToken cancellationToken = default);
    Task<bool> CanEvaluateOccurrenceAsync(Guid coordinatorUserId, Guid branchId, string? gradeName, string? sectionName, string? subjectName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetAuthorizedGradeNamesAsync(Guid coordinatorUserId, Guid branchId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> GetAuthorizedSubjectNamesAsync(Guid coordinatorUserId, Guid branchId, CancellationToken cancellationToken = default);
}
