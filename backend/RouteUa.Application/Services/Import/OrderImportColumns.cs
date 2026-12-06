namespace RouteUa.Application.Services.Import;

// Колонки файлу імпорту замовлень (шаблон xlsx і csv мають ті самі заголовки).
// Після цих колонок у шаблоні йде по колонці на кожен товар бізнесу (у клітинці — кількість).
public static class OrderImportColumns
{
    public const string DeliveryDate = "Дата доставки";
    public const string Phone = "Телефон";
    public const string CustomerName = "Клієнт";
    public const string Street = "Вулиця";
    public const string House = "Будинок";
    public const string Entrance = "Під'їзд";
    public const string Floor = "Поверх";
    public const string Apartment = "Квартира";
    public const string WindowFrom = "Вікно з";
    public const string WindowTo = "Вікно до";
    public const string Comment = "Коментар";

    public static readonly IReadOnlyList<string> All =
        [DeliveryDate, Phone, CustomerName, Street, House, Entrance, Floor, Apartment, WindowFrom, WindowTo, Comment];

    public static readonly IReadOnlyList<string> Required = [DeliveryDate, Phone, Street, House];

    // Порівнюємо заголовки без регістру, зайвих пробілів і з різними апострофами (' ʼ ’).
    public static string NormalizeHeader(string header) =>
        header.Trim().Replace('ʼ', '\'').Replace('’', '\'').ToLowerInvariant();
}
