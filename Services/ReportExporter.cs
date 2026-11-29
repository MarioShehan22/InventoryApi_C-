using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace InventoryApi.Services;

/// <summary>A generic table that every report returns. It can be shown as JSON or exported to Excel / PDF / CSV.</summary>
public class ReportTable
{
    public string Title { get; set; } = string.Empty;
    public string FileName { get; set; } = "report";
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public List<string> Columns { get; set; } = new();
    public List<object?[]> Rows { get; set; } = new();
}

public static class ReportExporter
{
    public static string Format(object? value) => value switch
    {
        null => string.Empty,
        decimal d => d.ToString("N2", CultureInfo.InvariantCulture),
        double d => d.ToString("N2", CultureInfo.InvariantCulture),
        DateTime dt => dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        bool b => b ? "Yes" : "No",
        _ => value.ToString() ?? string.Empty
    };

    // ---------------- Excel ----------------
    public static byte[] ToExcel(ReportTable table)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Report");

        sheet.Cell(1, 1).Value = table.Title;
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Cell(1, 1).Style.Font.FontSize = 14;
        sheet.Cell(2, 1).Value = "Generated (UTC): " + table.GeneratedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        const int headerRow = 4;
        for (var c = 0; c < table.Columns.Count; c++)
            sheet.Cell(headerRow, c + 1).Value = table.Columns[c];

        var header = sheet.Range(headerRow, 1, headerRow, Math.Max(table.Columns.Count, 1));
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.LightGray;

        for (var r = 0; r < table.Rows.Count; r++)
        {
            var row = table.Rows[r];
            for (var c = 0; c < row.Length; c++)
                SetCell(sheet.Cell(headerRow + 1 + r, c + 1), row[c]);
        }

        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void SetCell(IXLCell cell, object? value)
    {
        switch (value)
        {
            case null:
                break;
            case decimal d:
                cell.Value = (double)d;
                cell.Style.NumberFormat.Format = "#,##0.00";
                break;
            case double d:
                cell.Value = d;
                cell.Style.NumberFormat.Format = "#,##0.00";
                break;
            case int i:
                cell.Value = (double)i;
                break;
            case long l:
                cell.Value = (double)l;
                break;
            case DateTime dt:
                cell.Value = dt;
                cell.Style.DateFormat.Format = "yyyy-mm-dd hh:mm";
                break;
            case DateOnly d:
                cell.Value = d.ToDateTime(TimeOnly.MinValue);
                cell.Style.DateFormat.Format = "yyyy-mm-dd";
                break;
            case bool b:
                cell.Value = b;
                break;
            default:
                cell.Value = value.ToString() ?? string.Empty;
                break;
        }
    }

    // ---------------- CSV ----------------
    public static byte[] ToCsv(ReportTable table)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", table.Columns.Select(Escape)));
        foreach (var row in table.Rows)
            sb.AppendLine(string.Join(",", row.Select(v => Escape(Format(v)))));

        var utf8 = new UTF8Encoding(true); // BOM so Excel opens it correctly
        return utf8.GetPreamble().Concat(utf8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Escape(string value) =>
        value.Contains(',') || value.Contains('"') || value.Contains('\n')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;

    // ---------------- PDF ----------------
    public static byte[] ToPdf(ReportTable table)
    {
        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(30);
                page.DefaultTextStyle(x => x.FontSize(9));

                page.Header().Column(col =>
                {
                    col.Item().Text(table.Title).FontSize(16).Bold();
                    col.Item().Text("Generated (UTC): " + table.GeneratedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))
                        .FontSize(8).FontColor(Colors.Grey.Darken1);
                });

                page.Content().PaddingVertical(10).Table(t =>
                {
                    t.ColumnsDefinition(cd =>
                    {
                        foreach (var _ in table.Columns) cd.RelativeColumn();
                    });

                    t.Header(h =>
                    {
                        foreach (var column in table.Columns)
                            h.Cell().Background(Colors.Grey.Lighten2).Padding(4).Text(column).Bold();
                    });

                    foreach (var row in table.Rows)
                        foreach (var value in row)
                            t.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).Padding(4).Text(Format(value));
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("Page ");
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf();
    }
}
