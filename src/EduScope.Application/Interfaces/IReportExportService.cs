using EduScope.Contracts.Reports;

namespace EduScope.Application.Interfaces;

public interface IReportExportService
{
    Task<ReportExportResult> ExportReportAsync(
        string reportKey,
        ReportExportFormat format,
        ReportFilterRequest filter,
        CancellationToken ct = default);
}
