using EduScope.Contracts.Quality;

namespace EduScope.Application.Interfaces;

public interface ICorrectiveActionService
{
    Task<CorrectiveActionBoardDto> GetBoardAsync(CorrectiveActionFilter? filter = null, CancellationToken ct = default);
    Task<List<CorrectiveActionSummaryDto>> GetMyActionsAsync(CorrectiveActionFilter? filter = null, CancellationToken ct = default);
    Task<List<CorrectiveActionSummaryDto>> GetByAssessmentInstanceAsync(Guid assessmentInstanceId, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto?> GetDetailAsync(Guid id, CancellationToken ct = default);
    Task<List<CorrectiveActionAssigneeOptionDto>> GetEligibleAssigneesAsync(Guid? branchId = null, Guid? assessmentInstanceId = null, CancellationToken ct = default);

    Task<CorrectiveActionDetailDto> CreateAsync(CreateCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> UpdateAsync(Guid id, UpdateCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> AssignAsync(Guid id, AssignCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> StartWorkAsync(Guid id, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> AddUpdateAsync(Guid id, AddCorrectiveActionUpdateRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> SubmitForVerificationAsync(Guid id, SubmitCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> VerifyAndCloseAsync(Guid id, VerifyCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> ReturnForWorkAsync(Guid id, ReturnCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> ReopenAsync(Guid id, ReopenCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);
    Task<CorrectiveActionDetailDto> CancelAsync(Guid id, CancelCorrectiveActionRequest request, string actorEmail, CancellationToken ct = default);

    Task<(Stream stream, string contentType, string fileName)?> GetEvidenceFileAsync(Guid correctiveActionId, Guid fileId, CancellationToken ct = default);
}
