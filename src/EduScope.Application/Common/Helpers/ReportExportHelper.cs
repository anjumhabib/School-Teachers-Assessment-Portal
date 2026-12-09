using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using EduScope.Contracts.Reports;

namespace EduScope.Application.Common.Helpers;

public static partial class ReportExportHelper
{
    public const int MaxExportRows = 10_000;

    private static readonly HashSet<string> ValidReportKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        ReportTypes.AssessmentSummary,
        ReportTypes.CoordinatorWorkload,
        ReportTypes.TeacherObservations,
        ReportTypes.StudentAssessments,
        ReportTypes.CorrectiveActions,
        ReportTypes.SchoolComparison
    };

    private static readonly char[] FormulaTriggerChars = ['=', '+', '-', '@', '\t', '\r', '\n'];

    [GeneratedRegex(@"[^a-zA-Z0-9_\-]+", RegexOptions.Compiled)]
    private static partial Regex UnsafeFileNameCharsRegex();

    [GeneratedRegex(@"_{2,}", RegexOptions.Compiled)]
    private static partial Regex MultiUnderscoreRegex();

    public static ReportExportFormat ParseFormat(string? format)
    {
        if (string.IsNullOrWhiteSpace(format))
            throw new ArgumentException("Export format is required. Supported formats: docx, pdf, csv.", nameof(format));

        return format.Trim().ToLowerInvariant() switch
        {
            "docx" => ReportExportFormat.Docx,
            "pdf" => ReportExportFormat.Pdf,
            "csv" => ReportExportFormat.Csv,
            _ => throw new ArgumentException($"Unsupported export format '{format}'. Supported formats: docx, pdf, csv.", nameof(format))
        };
    }

    public static string ValidateReportKey(string? reportKey)
    {
        if (string.IsNullOrWhiteSpace(reportKey))
            throw new ArgumentException("Report identifier is required.", nameof(reportKey));

        var trimmed = reportKey.Trim().ToLowerInvariant();
        if (!ValidReportKeys.Contains(trimmed))
            throw new ArgumentException($"Unsupported report identifier '{reportKey}'.", nameof(reportKey));

        return trimmed;
    }

    public static string GetContentType(ReportExportFormat format) => format switch
    {
        ReportExportFormat.Docx => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ReportExportFormat.Pdf => "application/pdf",
        ReportExportFormat.Csv => "text/csv; charset=utf-8",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported export format.")
    };

    public static string GetFileExtension(ReportExportFormat format) => format switch
    {
        ReportExportFormat.Docx => ".docx",
        ReportExportFormat.Pdf => ".pdf",
        ReportExportFormat.Csv => ".csv",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported export format.")
    };

    public static string GetReportDisplayTitle(string reportKey) => reportKey.ToLowerInvariant() switch
    {
        ReportTypes.AssessmentSummary => "School Assessment Summary",
        ReportTypes.CoordinatorWorkload => "Coordinator Work Summary",
        ReportTypes.TeacherObservations => "Teacher Observation Summary",
        ReportTypes.StudentAssessments => "Student Assessment Summary",
        ReportTypes.CorrectiveActions => "Corrective Actions Summary",
        ReportTypes.SchoolComparison => "School Comparison",
        _ => "School Report"
    };

    public static string GetPermissionForFormat(ReportExportFormat format) => format switch
    {
        ReportExportFormat.Docx => "Reports.ExportDOCX",
        ReportExportFormat.Pdf => "Reports.ExportPDF",
        ReportExportFormat.Csv => "Reports.ExportCSV",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unsupported export format.")
    };

    public static string BuildSafeFileName(
        string reportKey,
        ReportExportFormat format,
        DateTime? dateFrom,
        DateTime? dateTo,
        DateTime localToday)
    {
        var titleSlug = reportKey.ToLowerInvariant() switch
        {
            ReportTypes.AssessmentSummary => "Assessment_Summary",
            ReportTypes.CoordinatorWorkload => "Coordinator_Work_Summary",
            ReportTypes.TeacherObservations => "Teacher_Observation_Summary",
            ReportTypes.StudentAssessments => "Student_Assessment_Summary",
            ReportTypes.CorrectiveActions => "Corrective_Actions_Summary",
            ReportTypes.SchoolComparison => "School_Comparison",
            _ => "School_Report"
        };

        string datePart;
        if (dateFrom.HasValue && dateTo.HasValue)
            datePart = $"{dateFrom.Value:yyyy-MM-dd}_to_{dateTo.Value:yyyy-MM-dd}";
        else if (dateFrom.HasValue)
            datePart = $"from_{dateFrom.Value:yyyy-MM-dd}";
        else if (dateTo.HasValue)
            datePart = $"to_{dateTo.Value:yyyy-MM-dd}";
        else
            datePart = $"as_of_{localToday:yyyy-MM-dd}";

        var rawBase = $"EduScope_{titleSlug}_{datePart}";
        var sanitized = SanitizeFileNameSegment(rawBase);
        return $"{sanitized}{GetFileExtension(format)}";
    }

    public static string SanitizeFileNameSegment(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "EduScope_Report";

        // Strip any path traversal or control chars first
        var stripped = input.Replace("..", "_", StringComparison.Ordinal)
                            .Replace("/", "_", StringComparison.Ordinal)
                            .Replace("\\", "_", StringComparison.Ordinal);

        var cleaned = UnsafeFileNameCharsRegex().Replace(stripped, "_");
        cleaned = MultiUnderscoreRegex().Replace(cleaned, "_").Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? "EduScope_Report" : cleaned;
    }

    /// <summary>
    /// Neutralizes spreadsheet formula injection (DDE / CSV injection) and applies RFC 4180 quoting.
    /// Do NOT pass typed numeric cells through this method; use <see cref="FormatCsvNumeric"/> instead.
    /// </summary>
    public static string SanitizeCsvTextCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var safe = value;

        // Check both the raw first character and the first non-whitespace/control character
        bool needsPrefix = false;
        if (Array.IndexOf(FormulaTriggerChars, safe[0]) >= 0)
        {
            needsPrefix = true;
        }
        else
        {
            for (int i = 0; i < safe.Length; i++)
            {
                char ch = safe[i];
                if (char.IsWhiteSpace(ch) || char.IsControl(ch))
                {
                    if (ch == '\t' || ch == '\r' || ch == '\n')
                    {
                        needsPrefix = true;
                        break;
                    }
                    continue;
                }

                if (Array.IndexOf(FormulaTriggerChars, ch) >= 0)
                    needsPrefix = true;
                break;
            }
        }

        if (needsPrefix)
        {
            safe = "'" + safe;
        }

        return EscapeCsvField(safe);
    }

    public static string EscapeCsvField(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        bool mustQuote = value.IndexOfAny([',', '"', '\r', '\n']) >= 0;
        if (!mustQuote)
            return value;

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    public static string FormatCsvNumeric(decimal? value, string format = "0.##")
    {
        if (!value.HasValue)
            return string.Empty;

        return value.Value.ToString(format, CultureInfo.InvariantCulture);
    }

    public static string FormatCsvInteger(int? value)
    {
        if (!value.HasValue)
            return string.Empty;

        return value.Value.ToString(CultureInfo.InvariantCulture);
    }

    public static string FormatDisplayDate(DateTime? dt)
        => dt.HasValue ? dt.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "N/A";

    public static string FormatDisplayDateTimeLocal(DateTime? utc, string timeZoneId)
    {
        if (!utc.HasValue)
            return "N/A";

        var tz = SchoolDateTimeHelper.ResolveTimeZone(timeZoneId);
        var utcVal = DateTime.SpecifyKind(utc.Value, DateTimeKind.Utc);
        var local = TimeZoneInfo.ConvertTimeFromUtc(utcVal, tz);
        return local.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
    }

    public static string FormatNullablePercent(decimal? value, string format = "0.##")
        => value.HasValue ? $"{value.Value.ToString(format, CultureInfo.InvariantCulture)}%" : "N/A";

    public static string FormatNullableHours(decimal? value)
        => value.HasValue ? $"{value.Value.ToString("0.#", CultureInfo.InvariantCulture)} hrs" : "N/A";

    public static Dictionary<string, object?> BuildAuditFilterSummary(ReportFilterRequest? filter)
    {
        if (filter == null)
            return new Dictionary<string, object?>();

        var summary = new Dictionary<string, object?>();
        if (filter.DateFrom.HasValue) summary["dateFrom"] = filter.DateFrom.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (filter.DateTo.HasValue) summary["dateTo"] = filter.DateTo.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (filter.AcademicSessionId.HasValue) summary["academicSessionId"] = filter.AcademicSessionId.Value;
        if (filter.SchoolId.HasValue) summary["schoolId"] = filter.SchoolId.Value;
        if (filter.BranchId.HasValue) summary["branchId"] = filter.BranchId.Value;
        if (filter.GradeClassId.HasValue) summary["gradeClassId"] = filter.GradeClassId.Value;
        if (filter.ClassSectionId.HasValue) summary["classSectionId"] = filter.ClassSectionId.Value;
        if (filter.SubjectId.HasValue) summary["subjectId"] = filter.SubjectId.Value;
        if (!string.IsNullOrWhiteSpace(filter.TargetType)) summary["targetType"] = filter.TargetType.Trim();
        if (!string.IsNullOrWhiteSpace(filter.Status)) summary["status"] = filter.Status.Trim();
        if (filter.CoordinatorId.HasValue) summary["coordinatorId"] = filter.CoordinatorId.Value;
        if (filter.TeacherId.HasValue) summary["teacherId"] = filter.TeacherId.Value;
        if (filter.AssignedToUserId.HasValue) summary["assignedToUserId"] = filter.AssignedToUserId.Value;
        if (!string.IsNullOrWhiteSpace(filter.Priority)) summary["priority"] = filter.Priority.Trim();
        if (!string.IsNullOrWhiteSpace(filter.SortBy)) summary["sortBy"] = filter.SortBy.Trim();
        if (!string.IsNullOrWhiteSpace(filter.SortDir)) summary["sortDir"] = filter.SortDir.Trim();
        if (!string.IsNullOrWhiteSpace(filter.Search)) summary["hasSearch"] = true;
        return summary;
    }
}
