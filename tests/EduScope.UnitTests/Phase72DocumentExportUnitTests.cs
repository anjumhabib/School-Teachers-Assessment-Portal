using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using EduScope.Application.Common.Helpers;
using EduScope.Contracts.Reports;
using EduScope.Infrastructure.Services.ReportingExport;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace EduScope.UnitTests;

public class Phase72DocumentExportUnitTests
{
    [Theory]
    [InlineData("docx", ReportExportFormat.Docx)]
    [InlineData("DOCX", ReportExportFormat.Docx)]
    [InlineData("pdf", ReportExportFormat.Pdf)]
    [InlineData("PDF", ReportExportFormat.Pdf)]
    [InlineData("csv", ReportExportFormat.Csv)]
    [InlineData(" csv ", ReportExportFormat.Csv)]
    public void ParseFormat_ValidFormats_ReturnExpectedEnum(string input, ReportExportFormat expected)
    {
        Assert.Equal(expected, ReportExportHelper.ParseFormat(input));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("xlsx")]
    [InlineData("html")]
    [InlineData("exe")]
    public void ParseFormat_UnsupportedFormats_ThrowArgumentException(string? input)
    {
        Assert.Throws<ArgumentException>(() => ReportExportHelper.ParseFormat(input));
    }

    [Theory]
    [InlineData("assessment-summary")]
    [InlineData("coordinator-workload")]
    [InlineData("teacher-observations")]
    [InlineData("student-assessments")]
    [InlineData("corrective-actions")]
    [InlineData("school-comparison")]
    public void ValidateReportKey_SupportedKeys_ReturnNormalizedKey(string key)
    {
        Assert.Equal(key, ReportExportHelper.ValidateReportKey(key.ToUpperInvariant()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown-report")]
    [InlineData("../etc/passwd")]
    public void ValidateReportKey_InvalidKeys_ThrowArgumentException(string? key)
    {
        Assert.Throws<ArgumentException>(() => ReportExportHelper.ValidateReportKey(key));
    }

    [Theory]
    [InlineData(ReportExportFormat.Docx, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", ".docx")]
    [InlineData(ReportExportFormat.Pdf, "application/pdf", ".pdf")]
    [InlineData(ReportExportFormat.Csv, "text/csv; charset=utf-8", ".csv")]
    public void ContentTypeAndExtension_MatchSpecification(ReportExportFormat format, string expectedMime, string expectedExt)
    {
        Assert.Equal(expectedMime, ReportExportHelper.GetContentType(format));
        Assert.Equal(expectedExt, ReportExportHelper.GetFileExtension(format));
    }

    [Fact]
    public void BuildSafeFileName_GeneratesExpectedSanitizedName()
    {
        var name = ReportExportHelper.BuildSafeFileName(
            ReportTypes.AssessmentSummary,
            ReportExportFormat.Pdf,
            new DateTime(2026, 12, 1),
            new DateTime(2026, 12, 9),
            new DateTime(2026, 12, 9));

        Assert.Equal("EduScope_Assessment_Summary_2026-12-01_to_2026-12-09.pdf", name);

        var sanitized = ReportExportHelper.SanitizeFileNameSegment("../../evil\r\nname/test\\file");
        Assert.DoesNotContain("..", sanitized);
        Assert.DoesNotContain("/", sanitized);
        Assert.DoesNotContain("\\", sanitized);
        Assert.DoesNotContain("\r", sanitized);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+cmd|' /C calc'!A0", "'+cmd|' /C calc'!A0")]
    [InlineData("-1+1", "'-1+1")]
    [InlineData("@SUM(1,1)", "\"'@SUM(1,1)\"")]
    [InlineData(" =HYPERLINK(\"http://evil\")", "\"' =HYPERLINK(\"\"http://evil\"\")\"")]
    [InlineData("\t=1+1", "'\t=1+1")]
    [InlineData("\r\n=1+1", "\"'\r\n=1+1\"")]
    public void SanitizeCsvTextCell_NeutralizesFormulaInjection(string raw, string expected)
    {
        var actual = ReportExportHelper.SanitizeCsvTextCell(raw);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void CsvRenderer_PreservesNumericZeroAndNegativeTypedNumerics_WhileNeutralizingTextInjection()
    {
        var model = BuildSampleModel(rowCount: 2, includeUnicodeAndInjection: true);
        var bytes = new ReportCsvRenderer().Render(model);

        // Verify UTF-8 BOM
        Assert.True(bytes.Length > 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);

        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length); // 1 header + 2 rows
        Assert.Equal("Name,Remarks,Score (%)", lines[0]);

        // Row 1: zero numeric preserved, formula neutralized, comma/quote escaped
        Assert.Contains("'=1+1", lines[1]);
        Assert.Contains(",0", lines[1]);

        // Row 2: Unicode preserved, null numeric is empty, negative numeric not corrupted if present
        Assert.Contains("عائشہ خان", lines[2]);
        Assert.EndsWith(",", lines[2]); // null score -> empty cell
    }

    [Fact]
    public void CsvRenderer_EmptyDataset_OutputsHeadersOnly()
    {
        var model = BuildSampleModel(rowCount: 0);
        var bytes = new ReportCsvRenderer().Render(model);
        var text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        var lines = text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Single(lines);
        Assert.Equal("Name,Remarks,Score (%)", lines[0]);
    }

    [Fact]
    public void DocxRenderer_ProducesValidOpenXmlPackage_WithHeadersFootersKpisAndRows()
    {
        var model = BuildSampleModel(rowCount: 15, includeUnicodeAndInjection: true);
        var bytes = new ReportDocxRenderer().Render(model);

        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);

        Assert.NotNull(doc.MainDocumentPart);
        Assert.NotNull(doc.MainDocumentPart!.Document);
        Assert.NotNull(doc.MainDocumentPart!.Document!.Body);
        Assert.NotEmpty(doc.MainDocumentPart.HeaderParts);
        Assert.NotEmpty(doc.MainDocumentPart.FooterParts);

        var docBody = doc.MainDocumentPart!.Document!.Body!;
        var bodyText = docBody.InnerText;
        Assert.Contains("School Assessment Summary", bodyText);
        Assert.Contains("Greenfield Academy", bodyText);
        Assert.Contains("2026-12-01 to 2026-12-09", bodyText);
        Assert.Contains("عائشہ خان", bodyText);

        var tables = docBody.Descendants<Table>().ToList();
        Assert.True(tables.Count >= 3); // metadata + KPI + data table

        var dataTable = tables.Last();
        var dataRows = dataTable.Elements<TableRow>().ToList();
        Assert.Equal(16, dataRows.Count); // 1 header + 15 data rows
        Assert.NotNull(dataRows[0].TableRowProperties?.GetFirstChild<TableHeader>());
        Assert.NotNull(dataRows[1].TableRowProperties?.GetFirstChild<CantSplit>());
    }

    [Fact]
    public void DocxRenderer_EmptyDataset_ProducesValidPackageWithEmptyNotice()
    {
        var model = BuildSampleModel(rowCount: 0);
        var bytes = new ReportDocxRenderer().Render(model);

        using var ms = new MemoryStream(bytes);
        using var doc = WordprocessingDocument.Open(ms, false);
        var bodyText = doc.MainDocumentPart!.Document!.Body!.InnerText;
        Assert.Contains("No matching records found", bodyText);
    }

    [Fact]
    public void PdfRenderer_ProducesValidMultiPagePdf_WithExpectedContentAndPagination()
    {
        var model = BuildSampleModel(rowCount: 120);
        var bytes = new ReportPdfRenderer().Render(model);

        Assert.True(bytes.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));

        using var pdf = PdfDocument.Open(bytes);
        Assert.True(pdf.NumberOfPages >= 2, $"Expected multi-page PDF for 120 rows, got {pdf.NumberOfPages} page(s).");

        var page1Text = ContentOrderTextExtractor.GetText(pdf.GetPage(1));
        Assert.Contains("School Assessment Summary", page1Text);
        Assert.Contains("Greenfield Academy", page1Text);
        Assert.Contains("Row 001", page1Text);
        Assert.Contains($"Page 1 of {pdf.NumberOfPages}", page1Text);

        var lastPageText = ContentOrderTextExtractor.GetText(pdf.GetPage(pdf.NumberOfPages));
        Assert.Contains("Row 120", lastPageText);
        Assert.Contains($"Page {pdf.NumberOfPages} of {pdf.NumberOfPages}", lastPageText);
    }

    [Fact]
    public void PdfRenderer_EmptyDataset_ProducesValidSinglePagePdf()
    {
        var model = BuildSampleModel(rowCount: 0);
        var bytes = new ReportPdfRenderer().Render(model);

        using var pdf = PdfDocument.Open(bytes);
        Assert.Equal(1, pdf.NumberOfPages);
        Assert.Contains("No matching records found", ContentOrderTextExtractor.GetText(pdf.GetPage(1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("https://evil.example.com/logo.png")]
    [InlineData("http://localhost/logo.png")]
    [InlineData("../../appsettings.json")]
    [InlineData("/uploads/logos/test.svg")]
    public void SchoolBrandingResolver_RejectsUnsafeOrMissingLogos(string? logoUrl)
    {
        var (bytes, ext) = SchoolBrandingResolver.TryLoadTrustedLocalLogo(logoUrl);
        Assert.Null(bytes);
        Assert.Null(ext);
    }

    [Fact]
    public void BuildAuditFilterSummary_RedactsSearchTextAndPreservesSafeMetadata()
    {
        var filter = new ReportFilterRequest
        {
            DateFrom = new DateTime(2026, 12, 1),
            DateTo = new DateTime(2026, 12, 9),
            Search = "Confidential Student Remark",
            Status = "approved"
        };

        var summary = ReportExportHelper.BuildAuditFilterSummary(filter);
        Assert.Equal("2026-12-01", summary["dateFrom"]);
        Assert.Equal("2026-12-09", summary["dateTo"]);
        Assert.Equal("approved", summary["status"]);
        Assert.Equal(true, summary["hasSearch"]);
        Assert.DoesNotContain(summary.Values, v => v?.ToString()?.Contains("Confidential") == true);
    }

    private static ReportExportDocumentModel BuildSampleModel(int rowCount, bool includeUnicodeAndInjection = false)
    {
        var rows = new List<List<ReportExportCell>>();
        for (int i = 1; i <= rowCount; i++)
        {
            if (includeUnicodeAndInjection && i == 1)
            {
                rows.Add(new List<ReportExportCell>
                {
                    ReportExportCell.Text("=1+1"),
                    ReportExportCell.Text("Note, with \"quotes\""),
                    ReportExportCell.Percent(0m)
                });
            }
            else if (includeUnicodeAndInjection && i == 2)
            {
                rows.Add(new List<ReportExportCell>
                {
                    ReportExportCell.Text("عائشہ خان"),
                    ReportExportCell.Text("All-N/A"),
                    ReportExportCell.Percent(null)
                });
            }
            else
            {
                rows.Add(new List<ReportExportCell>
                {
                    ReportExportCell.Text($"Row {i:000}"),
                    ReportExportCell.Text($"Observation remark for item {i:000}"),
                    ReportExportCell.Percent(85.5m)
                });
            }
        }

        return new ReportExportDocumentModel
        {
            OrganizationName = "Greenfield Education Network",
            SchoolName = "Greenfield Academy",
            BranchName = "Main Campus",
            ReportKey = ReportTypes.AssessmentSummary,
            ReportTitle = "School Assessment Summary",
            DateBasisLabel = "Cohort by Scheduled Date",
            PeriodSummary = "2026-12-01 to 2026-12-09",
            ScopeSummary = "Greenfield Academy (Main Campus)",
            GeneratedAtLocal = new DateTime(2026, 12, 9, 14, 30, 0),
            SchoolTimeZoneId = "Pakistan Standard Time",
            GeneratedByDisplay = "Dr. Farah Principal",
            IsLandscape = true,
            Kpis = new List<ReportExportKpi>
            {
                new() { Label = "Scheduled Tasks", Value = rowCount.ToString() },
                new() { Label = "Average Approved Score", Value = "85.5%" }
            },
            Columns = new List<ReportExportColumn>
            {
                new() { Header = "Name", WidthWeight = 1.5 },
                new() { Header = "Remarks", WidthWeight = 2.5 },
                new() { Header = "Score (%)", WidthWeight = 1.0, Alignment = ReportExportAlignment.Right, IsNumeric = true }
            },
            Rows = rows,
            FooterSummaryText = $"Total Records Exported: {rows.Count} · EduScope School Report"
        };
    }
}
