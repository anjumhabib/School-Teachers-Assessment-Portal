using EduScope.Contracts.Tasks;

namespace EduScope.Application.Interfaces;

public interface IAssignmentPlanService
{
    Task<AssignmentPlanDto> CreateAssignmentPlanAsync(CreateAssignmentPlanRequest request, string userEmail, CancellationToken ct = default);
    Task<List<AssignmentPlanDto>> GetAssignmentPlansAsync(AssignmentPlanFilter filter, CancellationToken ct = default);
    Task<AssignmentPlanDto?> GetAssignmentPlanByIdAsync(Guid id, CancellationToken ct = default);
    Task<AssignmentPlanDto> UpdateAssignmentPlanAsync(Guid id, UpdateAssignmentPlanRequest request, string userEmail, CancellationToken ct = default);
    Task<AssignmentPlanDto> PauseAssignmentPlanAsync(Guid id, string userEmail, CancellationToken ct = default);
    Task<AssignmentPlanDto> ResumeAssignmentPlanAsync(Guid id, string userEmail, CancellationToken ct = default);
    Task<AssignmentPlanDto> ReassignCoordinatorAsync(Guid id, ReassignCoordinatorRequest request, string userEmail, CancellationToken ct = default);
    Task<AssignmentPlanDto> CloseAssignmentPlanAsync(Guid id, string userEmail, CancellationToken ct = default);
    Task<GenerateDueOccurrencesResult> GenerateDueOccurrencesAsync(GenerateDueOccurrencesRequest request, string userEmail, CancellationToken ct = default);
    Task<List<ScheduleEventDto>> GetPlannerScheduleAsync(DateTime startDate, DateTime endDate, Guid? branchId = null, Guid? assigneeUserId = null, CancellationToken ct = default);
}
