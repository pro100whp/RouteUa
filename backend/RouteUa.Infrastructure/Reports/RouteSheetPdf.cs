using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Reports;

namespace RouteUa.Infrastructure.Reports;

// PDF маршрутного листа: шапка (кур'єр, машина, час, км), таблиця зупинок по порядку і QR-коди маршруту в Google Maps.
// Позначки — текстом («ЛІФТ», «БЕЗ СВІТЛА»): емодзі в PDF-шрифті немає.
public class RouteSheetPdf : IRouteSheetPdf
{
    static RouteSheetPdf() => PdfSettings.Apply();

    public byte[] Build(RouteSheet sheet) => Document.Create(container => container.Page(page =>
    {
        page.Size(PageSizes.A4);
        page.Margin(24);
        page.DefaultTextStyle(t => t.FontSize(9).FontFamily(PdfSettings.FontFamily));
        page.Header().Element(c => Header(c, sheet));
        page.Content().PaddingTop(8).Column(column =>
        {
            column.Spacing(10);
            column.Item().Element(c => StopsTable(c, sheet));
            column.Item().Element(c => QrCodes(c, sheet));
        });
        page.Footer().Row(row =>
        {
            row.RelativeItem().Text($"Сформовано {sheet.GeneratedAtKyiv:dd.MM.yyyy HH:mm} · RouteUA").FontSize(7).FontColor(Colors.Grey.Darken1);
            row.RelativeItem().AlignRight().Text(t =>
            {
                t.Span("Сторінка ").FontSize(7);
                t.CurrentPageNumber().FontSize(7);
                t.Span(" з ").FontSize(7);
                t.TotalPages().FontSize(7);
            });
        });
    })).GeneratePdf();

    private static void Header(IContainer container, RouteSheet sheet) =>
        container.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingBottom(6).Row(row =>
        {
            row.RelativeItem().Column(column =>
            {
                column.Item().Text(sheet.BusinessName).FontSize(10).FontColor(Colors.Grey.Darken2);
                column.Item().Text($"Маршрутний лист на {sheet.Date:dd.MM.yyyy}").FontSize(16).Bold();
                column.Item().Text($"Кур'єр: {sheet.CourierName}, {sheet.CourierPhone}");
                column.Item().Text($"Транспорт: {sheet.VehicleName}{(sheet.VehiclePlate != null ? $" ({sheet.VehiclePlate})" : "")}");
            });
            row.RelativeItem().AlignRight().Column(column =>
            {
                column.Item().AlignRight().Text($"Склад: {sheet.DepotAddress}");
                column.Item().AlignRight().Text($"Виїзд {sheet.PlannedStart:HH:mm} · повернення {sheet.PlannedEnd:HH:mm}");
                column.Item().AlignRight().Text($"Зупинок: {sheet.Stops.Count} · {sheet.PlannedKm ?? 0:0.#} км · {sheet.TotalWeightKg:0.#} кг").Bold();
            });
        });

    private static void StopsTable(IContainer container, RouteSheet sheet) => container.Table(table =>
    {
        table.ColumnsDefinition(c =>
        {
            c.ConstantColumn(22);   // №
            c.ConstantColumn(34);   // ETA
            c.RelativeColumn(3);    // адреса
            c.RelativeColumn(2.2f); // клієнт
            c.RelativeColumn(2.4f); // товари
            c.ConstantColumn(52);   // вікно
            c.ConstantColumn(56);   // позначки
            c.ConstantColumn(40);   // відмітка
        });
        table.Header(h =>
        {
            foreach (var title in new[] { "№", "ETA", "Адреса", "Клієнт, телефон", "Що везти", "Вікно", "Позначки", "Відм." })
                h.Cell().Background(Colors.Grey.Lighten3).Padding(3).Text(title).Bold();
        });

        foreach (var stop in sheet.Stops)
        {
            if (stop.ReloadBefore)
                table.Cell().ColumnSpan(8).Background(Colors.Grey.Lighten4).Padding(4)
                    .Text("Повернення на склад — завантажити наступну партію").Bold();
            Cell(table).Text(stop.Sequence.ToString()).Bold().FontSize(11);
            Cell(table).Text($"{stop.PlannedArrival:HH:mm}").Bold();
            Cell(table).Column(c =>
            {
                c.Item().Text(stop.Address).Bold();
                c.Item().Text(Place(stop));
                if (stop.Comment != null) c.Item().Text($"Коментар: {stop.Comment}").FontSize(8).Italic();
                foreach (var note in stop.Notes) c.Item().Text($"Нотатка: {note}").FontSize(8).FontColor(Colors.Grey.Darken2);
            });
            Cell(table).Column(c =>
            {
                c.Item().Text(stop.CustomerName);
                c.Item().Text(stop.CustomerPhone).Bold();
            });
            Cell(table).Column(c =>
            {
                c.Item().Text(stop.Items);
                c.Item().Text($"{stop.WeightKg:0.#} кг").FontColor(Colors.Grey.Darken1);
            });
            Cell(table).Text(Window(stop));
            Cell(table).Column(c =>
            {
                if (stop.NeedsLift) c.Item().Text($"ЛІФТ, {stop.Floor} пов.").Bold().FontColor(Colors.Orange.Darken3);
                if (stop.NoPower) c.Item().Text("БЕЗ СВІТЛА").Bold().FontColor(Colors.Red.Darken2);
            });
            Cell(table).Text("[ ] дост.\n[ ] не вд.").FontSize(7);
        }
    });

    private static IContainer Cell(TableDescriptor table) =>
        table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten1).PaddingVertical(4).PaddingHorizontal(3);

    // QR-коди: відсканувати телефоном — і маршрут відкриється в Google Maps (довгий — кількома частинами).
    private static void QrCodes(IContainer container, RouteSheet sheet) => container.ShowEntire().Column(column =>
    {
        column.Item().Text("Маршрут у Google Maps (відскануйте камерою телефона)").FontSize(11).Bold();
        column.Item().PaddingTop(6).Row(row =>
        {
            row.Spacing(12);
            foreach (var link in sheet.MapsLinks)
                row.ConstantItem(110).Column(c =>
                {
                    c.Item().Width(110).Height(110).Image(QrPng(link.Url));
                    c.Item().AlignCenter().Text(link.Label).FontSize(8);
                });
        });
    });

    private static byte[] QrPng(string url)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }

    private static string Place(RouteSheetStop stop) => string.Join(", ", new[]
    {
        stop.Entrance != null ? $"під'їзд {stop.Entrance}" : null,
        $"поверх {stop.Floor}",
        stop.Apartment != null ? $"кв. {stop.Apartment}" : null,
    }.Where(p => p != null));

    private static string Window(RouteSheetStop stop) =>
        stop.WindowFrom == null && stop.WindowTo == null ? "—" : $"{stop.WindowFrom:HH:mm}–{stop.WindowTo:HH:mm}";
}
