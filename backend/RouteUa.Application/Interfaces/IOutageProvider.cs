using RouteUa.Application.Planning;

namespace RouteUa.Application.Interfaces;

// Будинок, для якого питаємо графік відключень.
public record OutageAddress(int AddressId, string City, string Street, string House);

// Джерело графіків відключень світла (розділ 5.4). Вибір — OUTAGE_PROVIDER у .env:
// Yasno — група будинку з YASNO + графік групи (запасне — outage-data-ua), Dtek — портал ДТЕК Київські електромережі,
// Demo — згенеровані демо-графіки, Manual — лише ручне введення.
public interface IOutageProvider
{
    string Source { get; }   // значення OutageSchedules.Source: Yasno / Dtek / Demo / Manual

    // Проміжки «немає світла» в будинку на дату. null — провайдер нічого не завантажує (Manual).
    // Портал недоступний, захищений, адресу не знайдено → OutageProviderException з текстом українською.
    Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken);
}

// Провайдер, у якого графік залежить від черги (групи) будинку, як у YASNO: групу шукаємо рідко й зберігаємо в Addresses,
// а графік групи питаємо при кожному оновленні. OutageScheduleService використовує ці методи замість GetOutages.
public interface IOutageGroupProvider
{
    // Група будинку, напр. «23.1». Адреси не знайдено → OutageProviderException з AddressNotFound = true.
    Task<string> FindGroup(OutageAddress address, CancellationToken cancellationToken);

    // Графік групи на дату. Ланцюжок джерел — всередині провайдера; Source у результаті каже, яке спрацювало.
    // Жодне не дало графіка → OutageProviderException.
    Task<GroupOutages> GetGroupOutages(string group, DateOnly date, CancellationToken cancellationToken);
}

// Note — пояснення для диспетчера, якщо графік взято не з основного джерела (null — усе гаразд).
// Tentative — графік орієнтовний (тижневий шаблон): зберігаємо, але адреса лишається «не оновлено» й перепитується наступного разу.
public record GroupOutages(List<TimeRange> Ranges, string Source, string? Note = null, bool Tentative = false);

// PortalBlocked — портал не пускає зовсім (захист, ліміт): решту адрес у цьому оновленні не питаємо.
// AddressNotFound — джерело точно відповіло, що такої адреси (вулиці, будинку) не знає.
public class OutageProviderException(string message, bool portalBlocked = false, bool addressNotFound = false) : Exception(message)
{
    public bool PortalBlocked { get; } = portalBlocked;
    public bool AddressNotFound { get; } = addressNotFound;
}
