using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using A = DocumentFormat.OpenXml.Drawing;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;

namespace EduScope.Infrastructure.Services.ReportingExport;

internal sealed class ReportDocxRenderer
{
    private const string PrimaryHex = "1E3A5F";
    private const string AccentHex = "2B579A";
    private const string BorderHex = "CBD5E1";
    private const string LightFillHex = "F1F5FB";
    private const string ZebraFillHex = "F8FAFC";
    private const string MutedHex = "475569";

    public byte[] Render(ReportExportDocumentModel model)
    {
        using var ms = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(ms, WordprocessingDocumentType.Document, true))
        {
            var mainPart = doc.AddMainDocumentPart();
            mainPart.Document = new Document(new Body());
            var body = mainPart.Document.Body!;

            AddStylesPart(mainPart);

            int pageWidthDxa = model.IsLandscape ? 16838 : 11906;
            int pageHeightDxa = model.IsLandscape ? 11906 : 16838;
            int marginDxa = 720; // 0.5 inch
            int usableWidthDxa = pageWidthDxa - (marginDxa * 2);

            // Header & Footer
            var headerPart = mainPart.AddNewPart<HeaderPart>();
            BuildHeader(headerPart, model);
            string headerRelId = mainPart.GetIdOfPart(headerPart);

            var footerPart = mainPart.AddNewPart<FooterPart>();
            BuildFooter(footerPart, model);
            string footerRelId = mainPart.GetIdOfPart(footerPart);

            // Optional Logo
            if (model.LogoBytes != null && model.LogoBytes.Length > 0)
            {
                var imgType = string.Equals(model.LogoExtension, ".png", StringComparison.OrdinalIgnoreCase)
                    ? ImagePartType.Png
                    : ImagePartType.Jpeg;
                var imagePart = mainPart.AddImagePart(imgType);
                using (var imgStream = new MemoryStream(model.LogoBytes))
                {
                    imagePart.FeedData(imgStream);
                }
                string imgRelId = mainPart.GetIdOfPart(imagePart);
                body.AppendChild(CreateLogoParagraph(imgRelId));
            }

            // Institutional Header Block
            body.AppendChild(CreateTextParagraph(
                model.OrganizationName.ToUpperInvariant(),
                fontSizeHalfPts: 18, bold: true, colorHex: AccentHex, spaceAfter: 20));

            var schoolLine = string.IsNullOrWhiteSpace(model.BranchName)
                ? model.SchoolName
                : $"{model.SchoolName} — {model.BranchName}";
            body.AppendChild(CreateTextParagraph(
                schoolLine,
                fontSizeHalfPts: 22, bold: true, colorHex: PrimaryHex, spaceAfter: 40));

            body.AppendChild(CreateTextParagraph(
                model.ReportTitle,
                fontSizeHalfPts: 32, bold: true, colorHex: PrimaryHex, spaceAfter: 60));

            // Metadata summary table
            body.AppendChild(BuildMetadataTable(model, usableWidthDxa));
            body.AppendChild(CreateSpacerParagraph(80));

            // KPI Summary Grid
            if (model.Kpis.Count > 0)
            {
                body.AppendChild(CreateTextParagraph(
                    "Key Performance Summary",
                    fontSizeHalfPts: 22, bold: true, colorHex: PrimaryHex, spaceAfter: 60));
                body.AppendChild(BuildKpiTable(model.Kpis, usableWidthDxa));
                body.AppendChild(CreateSpacerParagraph(100));
            }

            // Detail Section
            body.AppendChild(CreateTextParagraph(
                $"Detailed Records ({model.Rows.Count:N0})",
                fontSizeHalfPts: 22, bold: true, colorHex: PrimaryHex, spaceAfter: 60));

            if (model.Rows.Count == 0)
            {
                body.AppendChild(CreateEmptyNoticeParagraph());
            }
            else
            {
                body.AppendChild(BuildDataTable(model, usableWidthDxa));
            }

            // Final summary paragraph right before SectionProperties (no trailing blank page)
            body.AppendChild(CreateTextParagraph(
                model.FooterSummaryText,
                fontSizeHalfPts: 17, bold: false, colorHex: MutedHex, spaceBefore: 100, spaceAfter: 0));

            // Page setup
            var sectProps = new SectionProperties(
                new HeaderReference { Type = HeaderFooterValues.Default, Id = headerRelId },
                new FooterReference { Type = HeaderFooterValues.Default, Id = footerRelId },
                new PageSize
                {
                    Width = (uint)pageWidthDxa,
                    Height = (uint)pageHeightDxa,
                    Orient = model.IsLandscape ? PageOrientationValues.Landscape : PageOrientationValues.Portrait
                },
                new PageMargin
                {
                    Top = marginDxa,
                    Bottom = marginDxa,
                    Left = (uint)marginDxa,
                    Right = (uint)marginDxa,
                    Header = 360,
                    Footer = 360,
                    Gutter = 0
                });
            body.AppendChild(sectProps);

            mainPart.Document.Save();
        }

        return ms.ToArray();
    }

    private static void AddStylesPart(MainDocumentPart mainPart)
    {
        var stylesPart = mainPart.AddNewPart<StyleDefinitionsPart>();
        var styles = new Styles(
            new DocDefaults(
                new RunPropertiesDefault(
                    new RunPropertiesBaseStyle(
                        new RunFonts { Ascii = "Calibri", HighAnsi = "Calibri", ComplexScript = "Calibri" },
                        new FontSize { Val = "20" },
                        new Color { Val = "1E293B" }))));
        stylesPart.Styles = styles;
        stylesPart.Styles.Save();
    }

    private static void BuildHeader(HeaderPart headerPart, ReportExportDocumentModel model)
    {
        var para = new Paragraph(
            new ParagraphProperties(
                new ParagraphBorders(new BottomBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex }),
                new SpacingBetweenLines { After = "60" }),
            new Run(
                new RunProperties(new FontSize { Val = "16" }, new Color { Val = MutedHex }, new Bold()),
                new Text($"{model.SchoolName}  |  {model.ReportTitle}")));
        headerPart.Header = new Header(para);
        headerPart.Header.Save();
    }

    private static void BuildFooter(FooterPart footerPart, ReportExportDocumentModel model)
    {
        var para = new Paragraph(
            new ParagraphProperties(
                new ParagraphBorders(new TopBorder { Val = BorderValues.Single, Size = 4, Color = BorderHex }),
                new Justification { Val = JustificationValues.Right },
                new SpacingBetweenLines { Before = "60" }),
            new Run(
                new RunProperties(new FontSize { Val = "16" }, new Color { Val = MutedHex }),
                new Text("EduScope School Report   ·   Page ") { Space = SpaceProcessingModeValues.Preserve }),
            new SimpleField { Instruction = " PAGE " },
            new Run(
                new RunProperties(new FontSize { Val = "16" }, new Color { Val = MutedHex }),
                new Text(" of ") { Space = SpaceProcessingModeValues.Preserve }),
            new SimpleField { Instruction = " NUMPAGES " });
        footerPart.Footer = new Footer(para);
        footerPart.Footer.Save();
    }

    private static Table BuildMetadataTable(ReportExportDocumentModel model, int usableWidthDxa)
    {
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = usableWidthDxa.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                CreateGridBorders(BorderHex)));

        int col1 = (int)(usableWidthDxa * 0.5);
        int col2 = usableWidthDxa - col1;
        table.AppendChild(new TableGrid(
            new GridColumn { Width = col1.ToString() },
            new GridColumn { Width = col2.ToString() }));

        var filtersText = model.AppliedFilters.Count == 0
            ? "Default / None"
            : string.Join(" · ", model.AppliedFilters.Select(f => $"{f.Label}: {f.Value}"));

        table.AppendChild(CreateMetadataRow(
            $"Reporting Period: {model.PeriodSummary}",
            $"Date Basis: {model.DateBasisLabel}",
            col1, col2));
        table.AppendChild(CreateMetadataRow(
            $"Scope: {model.ScopeSummary}",
            $"Generated: {model.GeneratedAtLocal:MMM d, yyyy h:mm tt} ({model.SchoolTimeZoneId})",
            col1, col2));
        table.AppendChild(CreateMetadataRow(
            $"Applied Filters: {filtersText}",
            string.IsNullOrWhiteSpace(model.GeneratedByDisplay) ? "Generated By: Authorized User" : $"Generated By: {model.GeneratedByDisplay}",
            col1, col2));

        return table;
    }

    private static TableRow CreateMetadataRow(string leftText, string rightText, int col1W, int col2W)
    {
        return new TableRow(
            new TableRowProperties(new CantSplit()),
            CreateStyledCell(leftText, col1W, LightFillHex, "334155", 17, false, ReportExportAlignment.Left),
            CreateStyledCell(rightText, col2W, LightFillHex, "334155", 17, false, ReportExportAlignment.Left));
    }

    private static Table BuildKpiTable(List<ReportExportKpi> kpis, int usableWidthDxa)
    {
        int cols = Math.Min(4, kpis.Count);
        int colWidth = usableWidthDxa / cols;

        var table = new Table(
            new TableProperties(
                new TableWidth { Width = usableWidthDxa.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                CreateGridBorders(BorderHex)));

        var grid = new TableGrid();
        for (int i = 0; i < cols; i++)
            grid.AppendChild(new GridColumn { Width = colWidth.ToString() });
        table.AppendChild(grid);

        for (int i = 0; i < kpis.Count; i += cols)
        {
            var row = new TableRow(new TableRowProperties(new CantSplit()));
            for (int c = 0; c < cols; c++)
            {
                if (i + c < kpis.Count)
                {
                    var kpi = kpis[i + c];
                    var cell = new TableCell(
                        new TableCellProperties(
                            new TableCellWidth { Width = colWidth.ToString(), Type = TableWidthUnitValues.Dxa },
                            new Shading { Val = ShadingPatternValues.Clear, Fill = LightFillHex },
                            CreateCellMargins(90, 90, 110, 110)),
                        CreateTextParagraph(kpi.Label.ToUpperInvariant(), 15, true, MutedHex, spaceAfter: 20),
                        CreateTextParagraph(kpi.Value, 26, true, PrimaryHex, spaceAfter: string.IsNullOrWhiteSpace(kpi.Subtext) ? 0 : 20));
                    if (!string.IsNullOrWhiteSpace(kpi.Subtext))
                        cell.AppendChild(CreateTextParagraph(kpi.Subtext, 15, false, MutedHex, spaceAfter: 0));
                    row.AppendChild(cell);
                }
                else
                {
                    row.AppendChild(CreateStyledCell(string.Empty, colWidth, LightFillHex, MutedHex, 16, false, ReportExportAlignment.Left));
                }
            }
            table.AppendChild(row);
        }

        return table;
    }

    private static Table BuildDataTable(ReportExportDocumentModel model, int usableWidthDxa)
    {
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = usableWidthDxa.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                CreateGridBorders(BorderHex)));

        double totalWeight = model.Columns.Sum(c => c.WidthWeight);
        if (totalWeight <= 0) totalWeight = model.Columns.Count;

        var colWidths = new int[model.Columns.Count];
        int allocated = 0;
        for (int i = 0; i < model.Columns.Count; i++)
        {
            if (i == model.Columns.Count - 1)
            {
                colWidths[i] = Math.Max(400, usableWidthDxa - allocated);
            }
            else
            {
                colWidths[i] = Math.Max(400, (int)Math.Round(usableWidthDxa * (model.Columns[i].WidthWeight / totalWeight)));
                allocated += colWidths[i];
            }
        }

        var grid = new TableGrid();
        foreach (var w in colWidths)
            grid.AppendChild(new GridColumn { Width = w.ToString() });
        table.AppendChild(grid);

        // Header Row (repeats across pages in Word)
        var headerRow = new TableRow(new TableRowProperties(new TableHeader(), new CantSplit()));
        for (int c = 0; c < model.Columns.Count; c++)
        {
            var col = model.Columns[c];
            headerRow.AppendChild(CreateStyledCell(
                col.Header, colWidths[c], PrimaryHex, "FFFFFF", 17, true, col.Alignment));
        }
        table.AppendChild(headerRow);

        // Data Rows
        for (int r = 0; r < model.Rows.Count; r++)
        {
            var rowData = model.Rows[r];
            string fill = r % 2 == 1 ? ZebraFillHex : "FFFFFF";
            var tr = new TableRow(new TableRowProperties(new CantSplit()));
            for (int c = 0; c < model.Columns.Count; c++)
            {
                var col = model.Columns[c];
                var text = c < rowData.Count ? rowData[c].DisplayText : "-";
                tr.AppendChild(CreateStyledCell(text, colWidths[c], fill, "1E293B", 17, false, col.Alignment));
            }
            table.AppendChild(tr);
        }

        return table;
    }

    private static TableCell CreateStyledCell(
        string text,
        int widthDxa,
        string fillHex,
        string colorHex,
        int fontSizeHalfPts,
        bool bold,
        ReportExportAlignment alignment)
    {
        var just = alignment switch
        {
            ReportExportAlignment.Right => JustificationValues.Right,
            ReportExportAlignment.Center => JustificationValues.Center,
            _ => JustificationValues.Left
        };

        var pProps = new ParagraphProperties(
            new Justification { Val = just },
            new SpacingBetweenLines { Before = "0", After = "0", Line = "240", LineRule = LineSpacingRuleValues.Auto });

        var rProps = new RunProperties(
            new FontSize { Val = fontSizeHalfPts.ToString() },
            new Color { Val = colorHex });
        if (bold) rProps.AppendChild(new Bold());

        var para = new Paragraph(pProps, new Run(rProps, new Text(text ?? string.Empty) { Space = SpaceProcessingModeValues.Preserve }));

        return new TableCell(
            new TableCellProperties(
                new TableCellWidth { Width = widthDxa.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center },
                new Shading { Val = ShadingPatternValues.Clear, Fill = fillHex },
                CreateCellMargins(70, 70, 85, 85)),
            para);
    }

    private static TableBorders CreateGridBorders(string colorHex) => new(
        new TopBorder { Val = BorderValues.Single, Size = 4, Color = colorHex },
        new BottomBorder { Val = BorderValues.Single, Size = 4, Color = colorHex },
        new LeftBorder { Val = BorderValues.Single, Size = 4, Color = colorHex },
        new RightBorder { Val = BorderValues.Single, Size = 4, Color = colorHex },
        new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4, Color = colorHex },
        new InsideVerticalBorder { Val = BorderValues.Single, Size = 4, Color = colorHex });

    private static TableCellMargin CreateCellMargins(int top, int bottom, int left, int right) => new(
        new TopMargin { Width = top.ToString(), Type = TableWidthUnitValues.Dxa },
        new BottomMargin { Width = bottom.ToString(), Type = TableWidthUnitValues.Dxa },
        new LeftMargin { Width = left.ToString(), Type = TableWidthUnitValues.Dxa },
        new RightMargin { Width = right.ToString(), Type = TableWidthUnitValues.Dxa });

    private static Paragraph CreateTextParagraph(
        string text,
        int fontSizeHalfPts,
        bool bold,
        string colorHex,
        int spaceBefore = 0,
        int spaceAfter = 40)
    {
        var rProps = new RunProperties(
            new FontSize { Val = fontSizeHalfPts.ToString() },
            new Color { Val = colorHex });
        if (bold) rProps.AppendChild(new Bold());

        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { Before = spaceBefore.ToString(), After = spaceAfter.ToString() }),
            new Run(rProps, new Text(text) { Space = SpaceProcessingModeValues.Preserve }));
    }

    private static Paragraph CreateSpacerParagraph(int spaceAfter) =>
        new(new ParagraphProperties(new SpacingBetweenLines { Before = "0", After = spaceAfter.ToString() }));

    private static Paragraph CreateEmptyNoticeParagraph() =>
        new(
            new ParagraphProperties(
                new Shading { Val = ShadingPatternValues.Clear, Fill = LightFillHex },
                new SpacingBetweenLines { Before = "60", After = "80" }),
            new Run(
                new RunProperties(new FontSize { Val = "20" }, new Color { Val = MutedHex }, new Italic()),
                new Text("No matching records found for the selected reporting period and filters.")));

    private static Paragraph CreateLogoParagraph(string relationshipId)
    {
        // 48px x 48px in EMUs (1 px = 9525 EMU) -> 457200 EMU
        const long cx = 457200L;
        const long cy = 457200L;

        var element = new Drawing(
            new DW.Inline(
                new DW.Extent { Cx = cx, Cy = cy },
                new DW.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                new DW.DocProperties { Id = 1U, Name = "SchoolLogo" },
                new DW.NonVisualGraphicFrameDrawingProperties(
                    new A.GraphicFrameLocks { NoChangeAspect = true }),
                new A.Graphic(
                    new A.GraphicData(
                        new PIC.Picture(
                            new PIC.NonVisualPictureProperties(
                                new PIC.NonVisualDrawingProperties { Id = 0U, Name = "SchoolLogo.png" },
                                new PIC.NonVisualPictureDrawingProperties()),
                            new PIC.BlipFill(
                                new A.Blip { Embed = relationshipId, CompressionState = A.BlipCompressionValues.Print },
                                new A.Stretch(new A.FillRectangle())),
                            new PIC.ShapeProperties(
                                new A.Transform2D(
                                    new A.Offset { X = 0L, Y = 0L },
                                    new A.Extents { Cx = cx, Cy = cy }),
                                new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle })))
                    { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" }))
            { DistanceFromTop = 0U, DistanceFromBottom = 0U, DistanceFromLeft = 0U, DistanceFromRight = 0U });

        return new Paragraph(
            new ParagraphProperties(new SpacingBetweenLines { After = "60" }),
            new Run(element));
    }
}
