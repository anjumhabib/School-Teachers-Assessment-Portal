using EduScope.Contracts.Reports;

namespace EduScope.Web.Models;

public class ReportsIndexViewModel
{
    public ReportFilterMetadataDto Metadata { get; set; } = new();
    public string ActiveReport { get; set; } = ReportTypes.AssessmentSummary;
    public ReportFilterRequest Filter { get; set; } = new();

    public bool IsUnauthorizedReport { get; set; }
    public string? ErrorMessage { get; set; }

    public SchoolAssessmentSummaryReportDto? AssessmentSummary { get; set; }
    public CoordinatorWorkloadReportDto? CoordinatorWorkload { get; set; }
    public TeacherObservationReportDto? TeacherObservations { get; set; }
    public StudentAssessmentReportDto? StudentAssessments { get; set; }
    public CorrectiveActionReportDto? CorrectiveActions { get; set; }
    public SchoolComparisonReportDto? SchoolComparison { get; set; }
}
