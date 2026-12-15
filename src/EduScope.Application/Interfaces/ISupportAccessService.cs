using EduScope.Contracts.Audit;

namespace EduScope.Application.Interfaces;

public interface ISupportAccessService
{
    Task<SupportSessionDto> StartSessionAsync(StartSupportSessionRequest request, CancellationToken ct = default);
    Task<SupportSessionDto?> EndSessionAsync(Guid sessionId, EndSupportSessionRequest? request = null, CancellationToken ct = default);
    Task<SupportSessionDto?> GetActiveSessionAsync(Guid? sessionId = null, CancellationToken ct = default);
    Task<IReadOnlyList<SupportSessionDto>> GetRecentSessionsAsync(int take = 20, CancellationToken ct = default);
}
