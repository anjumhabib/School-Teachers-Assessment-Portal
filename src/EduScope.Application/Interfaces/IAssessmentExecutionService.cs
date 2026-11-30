using EduScope.Contracts.Tasks;

namespace EduScope.Application.Interfaces;

public interface IAssessmentExecutionService
{
    Task<List<TaskDto>> GetTasksAsync(string? statusTab = null, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken ct = default);
    Task<TaskDto?> GetTaskByIdOrCodeAsync(string idOrCode, CancellationToken ct = default);
    Task<TaskDetailDto?> GetTaskDetailsAsync(string idOrCode, Guid? instanceId = null, CancellationToken ct = default);
    Task<AssessmentInstanceDto?> GetAssessmentInstanceAsync(Guid instanceId, CancellationToken ct = default);
    Task<AssessmentInstanceDto> SaveDraftAssessmentAsync(Guid instanceId, SaveAssessmentDraftRequest request, string userEmail, CancellationToken ct = default);
    Task<AssessmentInstanceDto> SubmitAssessmentAsync(Guid instanceId, SubmitAssessmentRequest request, string userEmail, CancellationToken ct = default);
    Task<StudentBatchRosterDto?> GetStudentBatchRosterAsync(Guid taskOccurrenceId, CancellationToken ct = default);
    Task<int> BatchSaveDraftAsync(BatchSaveDraftRequest request, string userEmail, CancellationToken ct = default);
    Task<int> BatchSubmitAsync(BatchSubmitRequest request, string userEmail, CancellationToken ct = default);
    Task<List<AssessmentInstanceDto>> GetAssessmentsListAsync(string? status = null, Guid? branchId = null, Guid? evaluatorUserId = null, string? targetType = null, CancellationToken ct = default);
}
