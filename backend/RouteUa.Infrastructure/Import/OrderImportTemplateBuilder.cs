using ClosedXML.Excel;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Import;

// Генерує xlsx-шаблон для імпорту замовлень (ClosedXML):
// аркуш «Замовлення» — заголовки колонок + по колонці на кожен активний товар; аркуш «Інструкція» — як заповнювати.
public class OrderImportTemplateBuilder : IOrderImportTemplateBuilder
{
    public const string OrdersSheetName = "Замовлення";

    public byte[] Build(IReadOnlyList<string> columns, IReadOnlyList<string> productNames)
    {
        using var workbook = new XLWorkbook();
        AddOrdersSheet(workbook, columns, productNames);
        AddInstructionSheet(workbook, productNames);

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void AddOrdersSheet(XLWorkbook workbook, IReadOnlyList<string> columns, IReadOnlyList<string> productNames)
    {
        var sheet = workbook.Worksheets.Add(OrdersSheetName);
        var headers = columns.Concat(productNames).ToList();
        for (var i = 0; i < headers.Count; i++)
        {
            var cell = sheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            // Колонки товарів підсвічуємо, щоб було видно, куди писати кількість.
            cell.Style.Fill.BackgroundColor = i < columns.Count ? XLColor.LightGray : XLColor.LightGreen;
        }
        // Дата, телефон, будинок, квартира, час — текстом, щоб Excel не перетворював «07.12» на дату чи «012» на 12.
        sheet.Columns(1, columns.Count).Style.NumberFormat.Format = "@";
        sheet.Row(1).Style.Alignment.WrapText = true;
        sheet.Columns(1, headers.Count).Width = 16;
        sheet.SheetView.FreezeRows(1);
    }

    private static void AddInstructionSheet(XLWorkbook workbook, IReadOnlyList<string> productNames)
    {
        var sheet = workbook.Worksheets.Add("Інструкція");
        string[] lines =
        [
            "Як заповнити шаблон",
            "",
            "Один рядок аркуша «Замовлення» = одне замовлення.",
            "Обов'язкові колонки: Дата доставки (ДД.ММ.РРРР), Телефон, Вулиця, Будинок.",
            "Клієнт — ім'я; потрібне, якщо клієнта з таким телефоном ще немає (буде створено нового).",
            "Телефон — у форматі 0671234567 або +380671234567.",
            "Поверх — число (якщо порожньо — 1). Вікно з / Вікно до — час ГГ:ХХ, наприклад 09:00.",
            "Колонки товарів (зелені) — кількість цілим числом; порожньо = 0. Хоча б один товар обов'язковий.",
            "Нові будинки буде знайдено на карті автоматично (OpenStreetMap).",
            "",
            "Товари бізнесу: " + string.Join(", ", productNames),
        ];
        for (var i = 0; i < lines.Length; i++)
        {
            sheet.Cell(i + 1, 1).Value = lines[i];
        }
        sheet.Cell(1, 1).Style.Font.Bold = true;
        sheet.Column(1).Width = 110;
    }
}
