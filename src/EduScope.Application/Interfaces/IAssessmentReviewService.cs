using EduScope.Contracts.Tasks;

namespace EduScope.Application.Interfaces;

public interface IAssessmentReviewService
{
    Task<List<PendingReviewDto>> GetPendingReviewsAsync(ReviewFilter filter, CancellationToken ct = default);
    Task<ReviewDetailDto?> GetReviewDetailAsync(Guid instanceId, CancellationToken ct = default);
    Task<AssessmentInstanceDto> ApproveAssessmentAsync(Guid instanceId, ApproveAssessmentRequest request, string userEmail, CancellationToken ct = default);
    Task<AssessmentInstanceDto> ReturnAssessmentAsync(Guid instanceId, ReturnAssessmentRequest request, string userEmail, CancellationToken ct = default);
}
