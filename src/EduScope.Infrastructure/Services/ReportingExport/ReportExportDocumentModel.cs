using System.Globalization;

namespace EduScope.Infrastructure.Services.ReportingExport;

public enum ReportExportAlignment
{
    Left = 0,
    Center = 1,
    Right = 2
}

public sealed class ReportExportColumn
{
    public string Header { get; init; } = string.Empty;
    public double WidthWeight { get; init; } = 1.0;
    public ReportExportAlignment Alignment { get; init; } = ReportExportAlignment.Left;
    public bool IsNumeric { get; init; }
}

public sealed class ReportExportCell
{
    public string DisplayText { get; init; } = string.Empty;
    public decimal? NumericValue { get; init; }
    public bool IsNumeric { get; init; }

    public static ReportExportCell Text(string? value, string fallback = "-")
        => new()
        {
            DisplayText = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim(),
            IsNumeric = false
        };

    public static ReportExportCell Count(int value)
        => new()
        {
            DisplayText = value.ToString(CultureInfo.InvariantCulture),
            NumericValue = value,
            IsNumeric = true
        };

    public static ReportExportCell Percent(decimal? value, string format = "0.##")
        => new()
        {
            DisplayText = value.HasValue ? $"{value.Value.ToString(format, CultureInfo.InvariantCulture)}%" : "N/A",
            NumericValue = value,
            IsNumeric = true
        };

    public static ReportExportCell Hours(decimal? value)
        => new()
        {
            DisplayText = value.HasValue ? $"{value.Value.ToString("0.#", CultureInfo.InvariantCulture)} hrs" : "N/A",
            NumericValue = value,
            IsNumeric = true
        };
}

public sealed class ReportExportKpi
{
    public string Label { get; init; } = string.Empty;
    public string Value { get; init; } = string.Empty;
    public string? Subtext { get; init; }
}

public sealed class ReportExportDocumentModel
{
    public string OrganizationName { get; init; } = "EduScope Institution";
    public string SchoolName { get; init; } = string.Empty;
    public string? BranchName { get; init; }
    public byte[]? LogoBytes { get; init; }
    public string? LogoExtension { get; init; }

    public string ReportKey { get; init; } = string.Empty;
    public string ReportTitle { get; init; } = string.Empty;
    public string DateBasisLabel { get; init; } = string.Empty;
    public string PeriodSummary { get; init; } = string.Empty;
    public string ScopeSummary { get; init; } = string.Empty;
    public List<(string Label, string Value)> AppliedFilters { get; init; } = new();

    public DateTime GeneratedAtLocal { get; init; }
    public string SchoolTimeZoneId { get; init; } = "Pakistan Standard Time";
    public string GeneratedByDisplay { get; init; } = string.Empty;
    public bool IsLandscape { get; init; } = true;

    public List<ReportExportKpi> Kpis { get; init; } = new();
    public List<ReportExportColumn> Columns { get; init; } = new();
    public List<List<ReportExportCell>> Rows { get; init; } = new();
    public string FooterSummaryText { get; init; } = string.Empty;
}
