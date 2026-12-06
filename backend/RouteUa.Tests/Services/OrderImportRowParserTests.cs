using RouteUa.Application.Dtos.Import;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Import;

namespace RouteUa.Tests.Services;

// Розбір рядка файлу імпорту: формати дат/часу, кількості товарів, помилки.
public class OrderImportRowParserTests
{
    private static readonly List<ImportProduct> Products =
    [
        new(1, "Вода питна 19 л", true),
        new(2, "Помпа механічна", true),
        new(3, "Старий товар", false),
    ];

    private static readonly string Tomorrow = KyivClock.Today.AddDays(1).ToString("dd.MM.yyyy");

    // Рядок з ключами у вигляді, як їх нормалізує OrderImportService.
    private static ImportRawRow Row(params (string Column, string Value)[] cells)
    {
        var values = cells.ToDictionary(c => OrderImportColumns.NormalizeHeader(c.Column), c => c.Value);
        return new ImportRawRow(2, values);
    }

    private static ImportRawRow ValidRow(params (string Column, string Value)[] overrides)
    {
        var cells = new Dictionary<string, string>
        {
            [OrderImportColumns.DeliveryDate] = Tomorrow,
            [OrderImportColumns.Phone] = "0671234567",
            [OrderImportColumns.Street] = "вул. Хрещатик",
            [OrderImportColumns.House] = "22",
            ["Вода питна 19 л"] = "2",
        };
        foreach (var (column, value) in overrides) cells[column] = value;
        return Row(cells.Select(kv => (kv.Key, kv.Value)).ToArray());
    }

    [Fact]
    public void Parse_ValidRow_HasNoErrors()
    {
        var row = OrderImportRowParser.Parse(ValidRow((OrderImportColumns.WindowFrom, "9:30"), (OrderImportColumns.Floor, "")), Products);

        Assert.Empty(row.Errors);
        Assert.Equal(new TimeOnly(9, 30), row.WindowFrom);
        Assert.Equal(1, row.Floor); // порожній поверх = 1
        Assert.Single(row.Items);
        Assert.Equal(2, row.Items[0].Quantity);
    }

    [Theory]
    [InlineData("0.4166666667", 10, 0)] // Excel: частка доби
    [InlineData("13:30", 13, 30)]
    [InlineData("08:05:00", 8, 5)]
    public void Parse_TimeFormats(string text, int hour, int minute)
    {
        var row = OrderImportRowParser.Parse(ValidRow((OrderImportColumns.WindowTo, text)), Products);

        Assert.Equal(new TimeOnly(hour, minute), row.WindowTo);
    }

    [Fact]
    public void Parse_IsoDate_IsAccepted()
    {
        var iso = KyivClock.Today.AddDays(2).ToString("yyyy-MM-dd");
        var row = OrderImportRowParser.Parse(ValidRow((OrderImportColumns.DeliveryDate, iso)), Products);

        Assert.Empty(row.Errors);
        Assert.Equal(KyivClock.Today.AddDays(2), row.DeliveryDate);
    }

    [Fact]
    public void Parse_CollectsAllErrors()
    {
        var row = OrderImportRowParser.Parse(ValidRow(
            (OrderImportColumns.DeliveryDate, "01.01.2020"),
            (OrderImportColumns.Phone, "123"),
            (OrderImportColumns.Floor, "abc"),
            ("Вода питна 19 л", "x")), Products);

        Assert.Contains(row.Errors, e => e.Contains("минулому"));
        Assert.Contains(row.Errors, e => e.Contains("Телефон"));
        Assert.Contains(row.Errors, e => e.Contains("Поверх"));
        Assert.Contains(row.Errors, e => e.Contains("ціле число"));
        Assert.Contains(row.Errors, e => e.Contains("жодного товару"));
    }

    [Fact]
    public void Parse_WindowFromAfterTo_IsError()
    {
        var row = OrderImportRowParser.Parse(ValidRow((OrderImportColumns.WindowFrom, "15:00"), (OrderImportColumns.WindowTo, "12:00")), Products);

        Assert.Contains(row.Errors, e => e.Contains("вікна"));
    }

    [Fact]
    public void Validate_InactiveProduct_IsError()
    {
        var row = OrderImportRowParser.Parse(ValidRow(("Старий товар", "1")), Products);

        Assert.Contains(row.Errors, e => e.Contains("вимкнено"));
    }

    [Fact]
    public void Validate_RejectsTamperedRowFromClient()
    {
        // Клієнт надіслав на commit рядок з від'ємною кількістю і чужим товаром — повторна перевірка має це зловити.
        var row = new OrderImportRowDto
        {
            DeliveryDate = KyivClock.Today.AddDays(1), Phone = "0671234567", Street = "вул. Хрещатик", House = "22",
            Items = [new OrderImportItemDto(1, "Вода питна 19 л", -5), new OrderImportItemDto(99, "Чужий", 1)],
        };

        var errors = OrderImportRowParser.Validate(row, Products);

        Assert.Contains(errors, e => e.Contains("більшою за 0"));
        Assert.Contains(errors, e => e.Contains("не знайдено"));
    }
}
