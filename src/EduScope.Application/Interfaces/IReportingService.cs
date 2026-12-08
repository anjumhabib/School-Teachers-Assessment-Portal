using EduScope.Contracts.Reports;

namespace EduScope.Application.Interfaces;

public interface IReportingService
{
    Task<ReportFilterMetadataDto> GetFilterMetadataAsync(CancellationToken ct = default);

    Task<SchoolAssessmentSummaryReportDto> GetAssessmentSummaryAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);

    Task<CoordinatorWorkloadReportDto> GetCoordinatorWorkloadAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);

    Task<TeacherObservationReportDto> GetTeacherObservationsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);

    Task<StudentAssessmentReportDto> GetStudentAssessmentsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);

    Task<CorrectiveActionReportDto> GetCorrectiveActionsAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);

    Task<SchoolComparisonReportDto> GetSchoolComparisonAsync(
        ReportFilterRequest filter,
        CancellationToken ct = default);
}
