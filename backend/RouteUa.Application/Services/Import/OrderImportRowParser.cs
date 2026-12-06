using System.Globalization;
using RouteUa.Application.Dtos.Import;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Import;

// Товар для розбору файлу: колонка в файлі з такою назвою → цей товар.
public record ImportProduct(int Id, string Name, bool IsActive);

// Перетворює рядок файлу (текст клітинок) на типізований рядок імпорту + список помилок формату.
// Чиста функція: без БД — легко тестувати. Перевірки, що потребують БД (чи є клієнт, адреса), — в OrderImportService.
public static class OrderImportRowParser
{
    private const int MaxFloor = 200;
    private static readonly string[] DateFormats = ["dd.MM.yyyy", "d.M.yyyy", "dd.MM.yy", "yyyy-MM-dd", "dd/MM/yyyy", "d/M/yyyy"];
    private static readonly string[] TimeFormats = ["H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss", "H.mm"];

    public static OrderImportRowDto Parse(ImportRawRow raw, IReadOnlyList<ImportProduct> products)
    {
        var row = new OrderImportRowDto { RowNumber = raw.RowNumber };
        string Cell(string column) => raw.Values.TryGetValue(OrderImportColumns.NormalizeHeader(column), out var value) ? value.Trim() : "";

        row.DeliveryDate = ParseDate(Cell(OrderImportColumns.DeliveryDate), row.Errors);
        row.Phone = Cell(OrderImportColumns.Phone);
        row.CustomerName = NullIfEmpty(Cell(OrderImportColumns.CustomerName));
        row.Street = Cell(OrderImportColumns.Street);
        row.House = Cell(OrderImportColumns.House);
        row.Entrance = NullIfEmpty(Cell(OrderImportColumns.Entrance));
        row.Floor = ParseFloor(Cell(OrderImportColumns.Floor), row.Errors);
        row.Apartment = NullIfEmpty(Cell(OrderImportColumns.Apartment));
        row.WindowFrom = ParseTime(Cell(OrderImportColumns.WindowFrom), OrderImportColumns.WindowFrom, row.Errors);
        row.WindowTo = ParseTime(Cell(OrderImportColumns.WindowTo), OrderImportColumns.WindowTo, row.Errors);
        row.Comment = NullIfEmpty(Cell(OrderImportColumns.Comment));
        row.Items = ParseItems(products, Cell, row.Errors);

        // Решта перевірок однакова для перегляду і для підтвердження імпорту.
        row.Errors.AddRange(Validate(row, products));
        return row;
    }

    // Перевірки вже типізованого рядка. Викликається і після розбору файлу, і ще раз перед збереженням
    // (клієнт надсилає рядки назад — їм не можна довіряти без повторної перевірки).
    public static List<string> Validate(OrderImportRowDto row, IReadOnlyList<ImportProduct> products)
    {
        var errors = new List<string>();
        if (row.DeliveryDate == null && row.Errors.Count == 0) errors.Add("Не вказано дату доставки.");
        if (row.DeliveryDate < KyivClock.Today) errors.Add("Дата доставки в минулому.");
        if (PhoneNormalizer.Normalize(row.Phone) == null) errors.Add($"Телефон «{row.Phone}» не схожий на український номер.");
        if (string.IsNullOrWhiteSpace(row.Street)) errors.Add("Не вказано вулицю.");
        if (string.IsNullOrWhiteSpace(row.House)) errors.Add("Не вказано номер будинку.");
        if (row.Floor is < 1 or > MaxFloor) errors.Add($"Поверх має бути від 1 до {MaxFloor}.");
        if (row.WindowFrom.HasValue && row.WindowTo.HasValue && row.WindowFrom >= row.WindowTo)
            errors.Add("Початок вікна доставки має бути раніше за кінець.");
        if (row.Items.Count == 0) errors.Add("Не вказано жодного товару (кількість у колонках товарів).");

        foreach (var item in row.Items)
        {
            var product = products.FirstOrDefault(p => p.Id == item.ProductId);
            if (product == null) errors.Add($"Товар «{item.ProductName}» не знайдено.");
            else if (!product.IsActive) errors.Add($"Товар «{product.Name}» вимкнено.");
            if (item.Quantity <= 0) errors.Add($"Кількість товару «{item.ProductName}» має бути більшою за 0.");
        }
        return errors;
    }

    private static List<OrderImportItemDto> ParseItems(IReadOnlyList<ImportProduct> products, Func<string, string> cell, List<string> errors)
    {
        var items = new List<OrderImportItemDto>();
        foreach (var product in products)
        {
            var text = cell(product.Name);
            if (text == "") continue;
            if (!int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var quantity) || quantity < 0)
            {
                errors.Add($"Кількість «{text}» для товару «{product.Name}» — має бути ціле число.");
                continue;
            }
            if (quantity > 0) items.Add(new OrderImportItemDto(product.Id, product.Name, quantity));
        }
        return items;
    }

    private static DateOnly? ParseDate(string text, List<string> errors)
    {
        if (text == "") return null; // «не вказано» додасть Validate
        if (DateOnly.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)) return date;
        // Excel інколи віддає дату числом — кількістю днів від 1900 року (наприклад, 46363).
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > 30000 and < 80000)
            return DateOnly.FromDateTime(DateTime.FromOADate(serial));
        errors.Add($"Дата «{text}» має бути у форматі ДД.ММ.РРРР.");
        return null;
    }

    private static TimeOnly? ParseTime(string text, string column, List<string> errors)
    {
        if (text == "") return null;
        if (TimeOnly.TryParseExact(text, TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return time;
        // Excel зберігає час як частку доби: 0.4166… = 10:00. Округлюємо до хвилин.
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var dayFraction) && dayFraction is >= 0 and < 1)
            return TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(Math.Round(dayFraction * 24 * 60)));
        errors.Add($"«{column}»: час «{text}» має бути у форматі ГГ:ХХ (наприклад, 09:30).");
        return null;
    }

    private static int ParseFloor(string text, List<string> errors)
    {
        if (text == "") return 1;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var floor)) return floor;
        errors.Add($"Поверх «{text}» має бути числом.");
        return 1;
    }

    private static string? NullIfEmpty(string text) => text == "" ? null : text;
}
