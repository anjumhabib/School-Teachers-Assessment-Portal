using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Shapes;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace EduScope.Infrastructure.Services.ReportingExport;

internal sealed class EduScopePdfFontResolver : IFontResolver
{
    private static readonly object LockObj = new();
    private static bool _initialized;

    public static void EnsureRegistered()
    {
        if (_initialized) return;
        lock (LockObj)
        {
            if (_initialized) return;
            GlobalFontSettings.FontResolver ??= new EduScopePdfFontResolver();
            _initialized = true;
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var key = (isBold, isItalic) switch
        {
            (true, true) => "EduScopeSans#BI",
            (true, false) => "EduScopeSans#B",
            (false, true) => "EduScopeSans#I",
            _ => "EduScopeSans#R"
        };
        return new FontResolverInfo(key);
    }

    public byte[]? GetFont(string faceName)
    {
        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        string[] candidates = faceName switch
        {
            "EduScopeSans#BI" => ["segoeuiz.ttf", "arialbi.ttf", "calibriz.ttf", "DejaVuSans-BoldOblique.ttf"],
            "EduScopeSans#B" => ["segoeuib.ttf", "arialbd.ttf", "calibrib.ttf", "DejaVuSans-Bold.ttf"],
            "EduScopeSans#I" => ["segoeuii.ttf", "ariali.ttf", "calibrii.ttf", "DejaVuSans-Oblique.ttf"],
            _ => ["segoeui.ttf", "arial.ttf", "calibri.ttf", "DejaVuSans.ttf"]
        };

        foreach (var file in candidates)
        {
            if (!string.IsNullOrWhiteSpace(fontsDir))
            {
                var winPath = Path.Combine(fontsDir, file);
                if (File.Exists(winPath))
                    return File.ReadAllBytes(winPath);
            }

            var linuxPath = Path.Combine("/usr/share/fonts/truetype/dejavu", file);
            if (File.Exists(linuxPath))
                return File.ReadAllBytes(linuxPath);
        }

        // Fallback to regular Arial/Segoe UI if a bold/italic variant is missing
        if (!string.IsNullOrWhiteSpace(fontsDir))
        {
            foreach (var fallback in new[] { "arial.ttf", "segoeui.ttf", "calibri.ttf" })
            {
                var p = Path.Combine(fontsDir, fallback);
                if (File.Exists(p))
                    return File.ReadAllBytes(p);
            }
        }

        throw new InvalidOperationException($"Unable to locate a system TrueType font for PDF rendering ({faceName}).");
    }
}

internal sealed class ReportPdfRenderer
{
    private static readonly Color PrimaryColor = Color.FromRgb(30, 58, 95);     // #1E3A5F
    private static readonly Color AccentColor = Color.FromRgb(43, 87, 154);     // #2B579A
    private static readonly Color BorderColor = Color.FromRgb(203, 213, 225);   // #CBD5E1
    private static readonly Color LightFillColor = Color.FromRgb(241, 245, 251);// #F1F5FB
    private static readonly Color ZebraFillColor = Color.FromRgb(248, 250, 252);// #F8FAFC
    private static readonly Color MutedColor = Color.FromRgb(71, 85, 105);      // #475569
    private static readonly Color InkColor = Color.FromRgb(30, 41, 59);         // #1E293B

    public byte[] Render(ReportExportDocumentModel model)
    {
        EduScopePdfFontResolver.EnsureRegistered();

        var doc = new Document();
        doc.Info.Title = model.ReportTitle;
        doc.Info.Author = "EduScope Institutional Reporting";
        doc.Info.Subject = $"{model.SchoolName} — {model.PeriodSummary}";

        var normal = doc.Styles["Normal"]!;
        normal.Font.Name = "Segoe UI";
        normal.Font.Size = 8.5;
        normal.Font.Color = InkColor;

        var section = doc.AddSection();
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.Orientation = model.IsLandscape ? Orientation.Landscape : Orientation.Portrait;
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.2);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.2);
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.7);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.5);
        section.PageSetup.HeaderDistance = Unit.FromCentimeter(0.7);
        section.PageSetup.FooterDistance = Unit.FromCentimeter(0.7);

        double usableWidthCm = model.IsLandscape ? 27.3 : 18.6;

        BuildHeader(section, model, usableWidthCm);
        BuildFooter(section, model, usableWidthCm);

        // Optional Logo
        if (model.LogoBytes != null && model.LogoBytes.Length > 0)
        {
            var logoPara = section.AddParagraph();
            logoPara.Format.SpaceAfter = Unit.FromPoint(4);
            var img = logoPara.AddImage($"base64:{Convert.ToBase64String(model.LogoBytes)}");
            img.LockAspectRatio = true;
            img.Height = Unit.FromCentimeter(1.2);
        }

        // Intro Header (Page 1 only)
        var orgPara = section.AddParagraph(model.OrganizationName.ToUpperInvariant());
        orgPara.Format.Font.Size = 8;
        orgPara.Format.Font.Bold = true;
        orgPara.Format.Font.Color = AccentColor;
        orgPara.Format.SpaceAfter = Unit.FromPoint(1);

        var schoolLine = string.IsNullOrWhiteSpace(model.BranchName)
            ? model.SchoolName
            : $"{model.SchoolName} — {model.BranchName}";
        var schoolPara = section.AddParagraph(schoolLine);
        schoolPara.Format.Font.Size = 10.5;
        schoolPara.Format.Font.Bold = true;
        schoolPara.Format.Font.Color = PrimaryColor;
        schoolPara.Format.SpaceAfter = Unit.FromPoint(2);

        var titlePara = section.AddParagraph(model.ReportTitle);
        titlePara.Format.Font.Size = 15;
        titlePara.Format.Font.Bold = true;
        titlePara.Format.Font.Color = PrimaryColor;
        titlePara.Format.SpaceAfter = Unit.FromPoint(6);

        // Metadata Summary Table
        BuildMetadataTable(section, model, usableWidthCm);

        // KPI Summary Grid
        if (model.Kpis.Count > 0)
        {
            var kpiHeading = section.AddParagraph("Key Performance Summary");
            kpiHeading.Format.Font.Size = 10;
            kpiHeading.Format.Font.Bold = true;
            kpiHeading.Format.Font.Color = PrimaryColor;
            kpiHeading.Format.SpaceBefore = Unit.FromPoint(8);
            kpiHeading.Format.SpaceAfter = Unit.FromPoint(4);

            BuildKpiTable(section, model.Kpis, usableWidthCm);
        }

        // Detail Table Heading
        var detailHeading = section.AddParagraph($"Detailed Records ({model.Rows.Count:N0})");
        detailHeading.Format.Font.Size = 10;
        detailHeading.Format.Font.Bold = true;
        detailHeading.Format.Font.Color = PrimaryColor;
        detailHeading.Format.SpaceBefore = Unit.FromPoint(10);
        detailHeading.Format.SpaceAfter = Unit.FromPoint(4);
        detailHeading.Format.KeepWithNext = true;

        if (model.Rows.Count == 0)
        {
            var emptyBox = section.AddParagraph("No matching records found for the selected reporting period and filters.");
            emptyBox.Format.Font.Italic = true;
            emptyBox.Format.Font.Color = MutedColor;
            emptyBox.Format.Shading.Color = LightFillColor;
            emptyBox.Format.SpaceBefore = Unit.FromPoint(4);
            emptyBox.Format.SpaceAfter = Unit.FromPoint(8);
        }
        else
        {
            BuildDataTable(section, model, usableWidthCm);
        }

        var footerNote = section.AddParagraph(model.FooterSummaryText);
        footerNote.Format.Font.Size = 7.5;
        footerNote.Format.Font.Color = MutedColor;
        footerNote.Format.SpaceBefore = Unit.FromPoint(6);

        var renderer = new PdfDocumentRenderer
        {
            Document = doc
        };
        renderer.RenderDocument();

        using var ms = new MemoryStream();
        renderer.PdfDocument.Save(ms, false);
        return ms.ToArray();
    }

    private static void BuildHeader(Section section, ReportExportDocumentModel model, double usableWidthCm)
    {
        var table = section.Headers.Primary.AddTable();
        table.Borders.Bottom.Width = 0.5;
        table.Borders.Bottom.Color = BorderColor;
        table.AddColumn(Unit.FromCentimeter(usableWidthCm * 0.6));
        table.AddColumn(Unit.FromCentimeter(usableWidthCm * 0.4));

        var row = table.AddRow();
        var left = row.Cells[0].AddParagraph($"{model.SchoolName} · {model.ReportTitle}");
        left.Format.Font.Size = 7.5;
        left.Format.Font.Bold = true;
        left.Format.Font.Color = MutedColor;

        var right = row.Cells[1].AddParagraph(model.PeriodSummary);
        right.Format.Alignment = ParagraphAlignment.Right;
        right.Format.Font.Size = 7.5;
        right.Format.Font.Color = MutedColor;
    }

    private static void BuildFooter(Section section, ReportExportDocumentModel model, double usableWidthCm)
    {
        var table = section.Footers.Primary.AddTable();
        table.Borders.Top.Width = 0.5;
        table.Borders.Top.Color = BorderColor;
        table.AddColumn(Unit.FromCentimeter(usableWidthCm * 0.65));
        table.AddColumn(Unit.FromCentimeter(usableWidthCm * 0.35));

        var row = table.AddRow();
        var left = row.Cells[0].AddParagraph("EduScope School Report — Official Institutional Record");
        left.Format.Font.Size = 7.5;
        left.Format.Font.Color = MutedColor;

        var right = row.Cells[1].AddParagraph();
        right.Format.Alignment = ParagraphAlignment.Right;
        right.Format.Font.Size = 7.5;
        right.Format.Font.Color = MutedColor;
        right.AddText("Page ");
        right.AddPageField();
        right.AddText(" of ");
        right.AddNumPagesField();
    }

    private static void BuildMetadataTable(Section section, ReportExportDocumentModel model, double usableWidthCm)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.4;
        table.Borders.Color = BorderColor;
        table.Shading.Color = LightFillColor;
        table.TopPadding = 3;
        table.BottomPadding = 3;
        table.LeftPadding = 5;
        table.RightPadding = 5;

        double half = usableWidthCm / 2.0;
        table.AddColumn(Unit.FromCentimeter(half));
        table.AddColumn(Unit.FromCentimeter(half));

        var filtersText = model.AppliedFilters.Count == 0
            ? "Default / None"
            : string.Join(" · ", model.AppliedFilters.Select(f => $"{f.Label}: {f.Value}"));

        AddMetaRow(table, $"Reporting Period: {model.PeriodSummary}", $"Date Basis: {model.DateBasisLabel}");
        AddMetaRow(table, $"Scope: {model.ScopeSummary}", $"Generated: {model.GeneratedAtLocal:MMM d, yyyy h:mm tt} ({model.SchoolTimeZoneId})");
        AddMetaRow(table, $"Applied Filters: {filtersText}",
            string.IsNullOrWhiteSpace(model.GeneratedByDisplay) ? "Generated By: Authorized User" : $"Generated By: {model.GeneratedByDisplay}");
    }

    private static void AddMetaRow(Table table, string leftText, string rightText)
    {
        var row = table.AddRow();
        var p1 = row.Cells[0].AddParagraph(leftText);
        p1.Format.Font.Size = 7.5;
        p1.Format.Font.Color = InkColor;

        var p2 = row.Cells[1].AddParagraph(rightText);
        p2.Format.Font.Size = 7.5;
        p2.Format.Font.Color = InkColor;
    }

    private static void BuildKpiTable(Section section, List<ReportExportKpi> kpis, double usableWidthCm)
    {
        int cols = Math.Min(4, kpis.Count);
        double colW = usableWidthCm / cols;

        var table = section.AddTable();
        table.Borders.Width = 0.4;
        table.Borders.Color = BorderColor;
        table.Shading.Color = LightFillColor;
        table.TopPadding = 4;
        table.BottomPadding = 4;
        table.LeftPadding = 5;
        table.RightPadding = 5;

        for (int i = 0; i < cols; i++)
            table.AddColumn(Unit.FromCentimeter(colW));

        for (int i = 0; i < kpis.Count; i += cols)
        {
            var row = table.AddRow();
            for (int c = 0; c < cols; c++)
            {
                if (i + c < kpis.Count)
                {
                    var kpi = kpis[i + c];
                    var cell = row.Cells[c];

                    var lbl = cell.AddParagraph(kpi.Label.ToUpperInvariant());
                    lbl.Format.Font.Size = 6.8;
                    lbl.Format.Font.Bold = true;
                    lbl.Format.Font.Color = MutedColor;
                    lbl.Format.SpaceAfter = Unit.FromPoint(1);

                    var val = cell.AddParagraph(kpi.Value);
                    val.Format.Font.Size = 11.5;
                    val.Format.Font.Bold = true;
                    val.Format.Font.Color = PrimaryColor;
                    val.Format.SpaceAfter = Unit.FromPoint(1);

                    if (!string.IsNullOrWhiteSpace(kpi.Subtext))
                    {
                        var sub = cell.AddParagraph(kpi.Subtext);
                        sub.Format.Font.Size = 6.8;
                        sub.Format.Font.Color = MutedColor;
                    }
                }
            }
        }
    }

    private static void BuildDataTable(Section section, ReportExportDocumentModel model, double usableWidthCm)
    {
        var table = section.AddTable();
        table.Borders.Width = 0.4;
        table.Borders.Color = BorderColor;
        table.TopPadding = 3;
        table.BottomPadding = 3;
        table.LeftPadding = 4;
        table.RightPadding = 4;

        double totalWeight = model.Columns.Sum(c => c.WidthWeight);
        if (totalWeight <= 0) totalWeight = model.Columns.Count;

        foreach (var col in model.Columns)
        {
            double w = usableWidthCm * (col.WidthWeight / totalWeight);
            var tc = table.AddColumn(Unit.FromCentimeter(Math.Max(1.0, w)));
            tc.Format.Alignment = col.Alignment switch
            {
                ReportExportAlignment.Right => ParagraphAlignment.Right,
                ReportExportAlignment.Center => ParagraphAlignment.Center,
                _ => ParagraphAlignment.Left
            };
        }

        // Repeating Header Row
        var headerRow = table.AddRow();
        headerRow.HeadingFormat = true;
        headerRow.Format.Font.Bold = true;
        headerRow.Format.Font.Size = 7.5;
        headerRow.Format.Font.Color = Colors.White;
        headerRow.Shading.Color = PrimaryColor;
        headerRow.VerticalAlignment = VerticalAlignment.Center;

        for (int c = 0; c < model.Columns.Count; c++)
        {
            var p = headerRow.Cells[c].AddParagraph(model.Columns[c].Header);
            p.Format.Alignment = model.Columns[c].Alignment switch
            {
                ReportExportAlignment.Right => ParagraphAlignment.Right,
                ReportExportAlignment.Center => ParagraphAlignment.Center,
                _ => ParagraphAlignment.Left
            };
        }

        // Data Rows
        for (int r = 0; r < model.Rows.Count; r++)
        {
            var rowData = model.Rows[r];
            var tr = table.AddRow();
            tr.VerticalAlignment = VerticalAlignment.Center;
            if (r % 2 == 1)
                tr.Shading.Color = ZebraFillColor;

            for (int c = 0; c < model.Columns.Count; c++)
            {
                var text = c < rowData.Count ? rowData[c].DisplayText : "-";
                var p = tr.Cells[c].AddParagraph(text);
                p.Format.Font.Size = 7.5;
                p.Format.Font.Color = InkColor;
                p.Format.Alignment = model.Columns[c].Alignment switch
                {
                    ReportExportAlignment.Right => ParagraphAlignment.Right,
                    ReportExportAlignment.Center => ParagraphAlignment.Center,
                    _ => ParagraphAlignment.Left
                };
            }
        }
    }
}
