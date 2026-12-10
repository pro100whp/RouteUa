using System.Globalization;
using ClosedXML.Excel;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Reports;

namespace RouteUa.Infrastructure.Reports;

// Експорт звітів: Excel — ClosedXML, PDF — QuestPDF (шрифт Lato з пакета QuestPDF містить кирилицю).
// Шапка однакова: назва бізнесу, назва звіту, період, дата формування.
public class ReportExporter : IReportExporter
{
    private static readonly CultureInfo Ukrainian = CultureInfo.GetCultureInfo("uk-UA");

    static ReportExporter() => PdfSettings.Apply();

    // ---------- Excel ----------

    public byte[] ToExcel(ReportDocument document)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Звіт");
        sheet.Cell(1, 1).Value = document.BusinessName;
        sheet.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        sheet.Cell(2, 1).Value = document.Title;
        sheet.Cell(2, 1).Style.Font.SetBold().Font.SetFontSize(12);
        sheet.Cell(3, 1).Value = $"Період: {document.Period}";
        sheet.Cell(4, 1).Value = $"Сформовано: {document.GeneratedAtKyiv:dd.MM.yyyy HH:mm}";
        sheet.Cell(4, 1).Style.Font.SetFontColor(XLColor.Gray);

        var row = 6;
        foreach (var section in document.Sections)
            row = WriteSection(sheet, section, row) + 2;

        sheet.Columns().AdjustToContents(6, 60);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    // Таблиця з заголовком; повертає номер останнього заповненого рядка.
    private static int WriteSection(IXLWorksheet sheet, ReportSection section, int row)
    {
        if (section.Title != null)
        {
            sheet.Cell(row, 1).Value = section.Title;
            sheet.Cell(row, 1).Style.Font.SetBold().Font.SetFontSize(12);
            row++;
        }
        for (var c = 0; c < section.Columns.Count; c++) sheet.Cell(row, c + 1).Value = section.Columns[c];
        var header = sheet.Range(row, 1, row, section.Columns.Count);
        header.Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E9ECEF"));
        header.SetAutoFilter();

        foreach (var cells in section.Rows) WriteRow(sheet, ++row, cells, bold: false);
        if (section.Total != null) WriteRow(sheet, ++row, section.Total, bold: true);
        if (section.Rows.Count == 0) sheet.Cell(++row, 1).Value = "Даних за період немає.";
        foreach (var note in section.Notes ?? [])
        {
            sheet.Cell(++row, 1).Value = note;
            sheet.Cell(row, 1).Style.Font.SetItalic().Font.SetFontColor(XLColor.Gray);
        }
        return row;
    }

    private static void WriteRow(IXLWorksheet sheet, int row, object?[] cells, bool bold)
    {
        for (var c = 0; c < cells.Length; c++)
        {
            var cell = sheet.Cell(row, c + 1);
            switch (cells[c])
            {
                case int number: cell.Value = number; break;
                case decimal number: cell.Value = number; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                case null: break;
                case var text: cell.Value = text.ToString(); break;
            }
            if (bold) cell.Style.Font.SetBold();
        }
    }

    // ---------- PDF ----------

    public byte[] ToPdf(ReportDocument document)
    {
        var wide = document.Sections.Any(s => s.Columns.Count > 6);
        return Document.Create(container => container.Page(page =>
        {
            page.Size(wide ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(28);
            page.DefaultTextStyle(t => t.FontSize(9).FontFamily(PdfSettings.FontFamily));
            page.Header().Element(c => Header(c, document));
            page.Content().PaddingTop(10).Column(column =>
            {
                column.Spacing(14);
                foreach (var section in document.Sections) column.Item().Element(c => Section(c, section));
            });
            page.Footer().AlignRight().Text(t =>
            {
                t.Span("Сторінка ").FontSize(8);
                t.CurrentPageNumber().FontSize(8);
                t.Span(" з ").FontSize(8);
                t.TotalPages().FontSize(8);
            });
        })).GeneratePdf();
    }

    private static void Header(IContainer container, ReportDocument document) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingBottom(6).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(document.BusinessName).FontSize(10).FontColor(Colors.Grey.Darken2);
                column.Item().Text(document.Title).FontSize(16).Bold();
                column.Item().Text($"Період: {document.Period}");
            });
            row.ConstantItem(150).AlignRight().AlignBottom()
                .Text($"Сформовано {document.GeneratedAtKyiv:dd.MM.yyyy HH:mm}").FontSize(8).FontColor(Colors.Grey.Darken1);
        });

    private static void Section(IContainer container, ReportSection section) => container.Column(column =>
    {
        if (section.Title != null) column.Item().PaddingBottom(4).Text(section.Title).FontSize(11).Bold();
        if (section.Rows.Count == 0)
        {
            column.Item().Text("Даних за період немає.").Italic().FontColor(Colors.Grey.Darken1);
            return;
        }
        column.Item().Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                foreach (var _ in section.Columns) columns.RelativeColumn();
            });
            // Заголовок числової колонки — праворуч, як і самі числа.
            table.Header(header =>
            {
                for (var i = 0; i < section.Columns.Count; i++)
                {
                    var cell = header.Cell().Background(Colors.Grey.Lighten3).Padding(3);
                    var isNumber = section.Rows[0].ElementAtOrDefault(i) is int or decimal;
                    (isNumber ? cell.AlignRight() : cell).Text(section.Columns[i]).Bold();
                }
            });
            foreach (var cells in section.Rows) TableRow(table, cells, bold: false);
            if (section.Total != null) TableRow(table, section.Total, bold: true);
        });
        foreach (var note in section.Notes ?? [])
            column.Item().PaddingTop(3).Text(note).FontSize(8).Italic().FontColor(Colors.Grey.Darken1);
    });

    private static void TableRow(TableDescriptor table, object?[] cells, bool bold)
    {
        foreach (var value in cells)
        {
            var cell = table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(3);
            var text = value is int or decimal ? cell.AlignRight().Text(Format(value)) : cell.Text(Format(value));
            if (bold) text.Bold();
        }
    }

    public static string Format(object? value) => value switch
    {
        null => "",
        decimal number => number.ToString("N2", Ukrainian),
        int number => number.ToString(Ukrainian),
        _ => value.ToString() ?? "",
    };
}

// Спільні налаштування QuestPDF: безкоштовна ліцензія Community (навчальний проєкт) і шрифт з кирилицею.
public static class PdfSettings
{
    public const string FontFamily = "Lato";
    private static bool _applied;

    public static void Apply()
    {
        if (_applied) return;
        QuestPDF.Settings.License = LicenseType.Community;
        _applied = true;
    }
}
