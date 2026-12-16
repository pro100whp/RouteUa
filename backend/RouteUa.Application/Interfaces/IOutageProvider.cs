using RouteUa.Application.Planning;

namespace RouteUa.Application.Interfaces;

public record OutageAddress(int AddressId, string City, string Street, string House);

public interface IOutageProvider
{
    string Source { get; }

    // null — провайдер нічого не завантажує (Manual); збій джерела → OutageProviderException.
    Task<List<TimeRange>?> GetOutages(OutageAddress address, DateOnly date, CancellationToken cancellationToken);
}

// Групу шукаємо рідко й зберігаємо в Addresses, а графік групи питаємо при кожному оновленні.
public interface IOutageGroupProvider
{
    Task<string> FindGroup(OutageAddress address, CancellationToken cancellationToken);

    Task<GroupOutages> GetGroupOutages(string group, DateOnly date, CancellationToken cancellationToken);
}

// Tentative — тижневий шаблон: зберігаємо, але адреса лишається «не оновлено» й перепитується.
public record GroupOutages(List<TimeRange> Ranges, string Source, string? Note = null, bool Tentative = false);

public class OutageProviderException(string message, bool portalBlocked = false, bool addressNotFound = false) : Exception(message)
{
    public bool PortalBlocked { get; } = portalBlocked;
    public bool AddressNotFound { get; } = addressNotFound;
}
