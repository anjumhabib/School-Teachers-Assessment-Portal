namespace EduScope.Contracts.Reports;

public enum ReportExportFormat
{
    Docx = 1,
    Pdf = 2,
    Csv = 3
}

public class ReportExportRequest
{
    public string ReportKey { get; set; } = string.Empty;
    public ReportExportFormat Format { get; set; }
    public ReportFilterRequest Filter { get; set; } = new();
}

public class ReportExportMetadata
{
    public string ReportKey { get; set; } = string.Empty;
    public string ReportTitle { get; set; } = string.Empty;
    public ReportExportFormat Format { get; set; }
    public int RowCount { get; set; }
    public DateTime GeneratedAtUtc { get; set; }
    public DateTime GeneratedAtLocal { get; set; }
    public string SchoolTimeZoneId { get; set; } = "Pakistan Standard Time";
    public long DurationMs { get; set; }
}

public class ReportExportResult
{
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string ContentType { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public ReportExportMetadata Metadata { get; set; } = new();
}
