using EduScope.Contracts.Observations;

namespace EduScope.Application.Interfaces;

public interface IObservationService
{
    Task<List<ObservationSummaryDto>> GetTeacherObservationsAsync(ObservationFilter? filter = null, CancellationToken ct = default);
    Task<ObservationDetailDto?> GetObservationDetailAsync(Guid assessmentInstanceId, CancellationToken ct = default);
    Task<List<ObservationSummaryDto>> GetAwaitingReleaseObservationsAsync(ObservationFilter? filter = null, CancellationToken ct = default);
    Task<List<ObservationSummaryDto>> GetSupervisoryObservationsAsync(ObservationFilter? filter = null, CancellationToken ct = default);
    Task<ObservationSummaryDto> ReleaseObservationAsync(Guid assessmentInstanceId, string userEmail, CancellationToken ct = default);
    Task<ObservationDetailDto> AcknowledgeObservationAsync(Guid assessmentInstanceId, AcknowledgeObservationRequest request, string userEmail, CancellationToken ct = default);
}
