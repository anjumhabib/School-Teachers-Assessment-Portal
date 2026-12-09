using System.Globalization;
using System.Text;
using EduScope.Application.Common.Helpers;

namespace EduScope.Infrastructure.Services.ReportingExport;

internal sealed class ReportCsvRenderer
{
    public byte[] Render(ReportExportDocumentModel model)
    {
        var sb = new StringBuilder(Math.Max(1024, model.Rows.Count * 160));

        // Header row
        for (int c = 0; c < model.Columns.Count; c++)
        {
            if (c > 0) sb.Append(',');
            sb.Append(ReportExportHelper.EscapeCsvField(model.Columns[c].Header));
        }
        sb.Append("\r\n");

        // Data rows
        foreach (var row in model.Rows)
        {
            for (int c = 0; c < model.Columns.Count; c++)
            {
                if (c > 0) sb.Append(',');
                var cell = c < row.Count ? row[c] : null;
                if (cell == null)
                    continue;

                if (cell.IsNumeric)
                {
                    if (cell.NumericValue.HasValue)
                    {
                        sb.Append(cell.NumericValue.Value.ToString("0.##", CultureInfo.InvariantCulture));
                    }
                }
                else
                {
                    sb.Append(ReportExportHelper.SanitizeCsvTextCell(cell.DisplayText));
                }
            }
            sb.Append("\r\n");
        }

        // UTF-8 with BOM for Microsoft Excel compatibility
        var utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        var preamble = utf8Bom.GetPreamble();
        var bodyBytes = utf8Bom.GetBytes(sb.ToString());
        var result = new byte[preamble.Length + bodyBytes.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(bodyBytes, 0, result, preamble.Length, bodyBytes.Length);
        return result;
    }
}
