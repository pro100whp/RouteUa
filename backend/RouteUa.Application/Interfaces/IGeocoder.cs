namespace RouteUa.Application.Interfaces;

// Результат геокодування: координати будинку і (якщо відомо) кількість поверхів.
public record GeocodeResult(decimal Latitude, decimal Longitude, int? Floors);

// Пошук координат за адресою. Реалізація — Nominatim (OpenStreetMap) в Infrastructure.
public interface IGeocoder
{
    // null — адресу не знайдено. Збій сервісу (таймаут, мережа) — теж null: користувач введе координати вручну.
    Task<GeocodeResult?> Geocode(string city, string street, string house, CancellationToken cancellationToken);

    // Пошук місця в Києві за довільною назвою («вулиця Хрещатик», «Поштова площа») — для дорожніх подій.
    // null — не знайдено або сервіс недоступний.
    Task<GeocodeResult?> GeocodePlace(string place, CancellationToken cancellationToken);
}
