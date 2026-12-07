using RouteUa.Application.Planning;

namespace RouteUa.Application.Interfaces;

// Будинок, для якого питаємо графік відключень.
public record OutageAddress(int AddressId, string City, string Street, string House);

// Джерело графіків відключень світла (розділ 5.4). Вибір — OUTAGE_PROVIDER у .env:
// Dtek — портал ДТЕК Київські електромережі, Demo — згенеровані демо-графіки, Manual — лише ручне введення.
public interface IOutageProvider
{
    string Source { get; }   // значення OutageSchedules.Source: Dtek / Demo / Manual

    // Проміжки «немає світла» в будинку на дату. null — провайдер нічого не завантажує (Manual).
    // Портал недоступний, захищений, адресу не знайдено → OutageProviderException з текстом українською.
    Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken);
}

// PortalBlocked — портал не пускає зовсім (захист, ліміт): решту адрес у цьому оновленні не питаємо.
public class OutageProviderException(string message, bool portalBlocked = false) : Exception(message)
{
    public bool PortalBlocked { get; } = portalBlocked;
}
