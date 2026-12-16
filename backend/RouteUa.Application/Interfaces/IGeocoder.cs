namespace RouteUa.Application.Interfaces;

public record GeocodeResult(decimal Latitude, decimal Longitude, int? Floors);

public interface IGeocoder
{
    // null — адресу не знайдено. Збій сервісу (таймаут, мережа) — теж null: користувач введе координати вручну.
    Task<GeocodeResult?> Geocode(string city, string street, string house, CancellationToken cancellationToken);

    Task<GeocodeResult?> GeocodePlace(string place, CancellationToken cancellationToken);
}
