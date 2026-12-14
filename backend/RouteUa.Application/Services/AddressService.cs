using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Customers;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services;

// Адреси = будинки. Спільні для всієї платформи (координати, поверховість, ліфт, берег — не персональні дані),
// тому фільтра за BusinessId тут немає. Нові будинки отримують координати через геокодер.
public class AddressService
{
    public const string DefaultCity = "Київ";
    private const int LiftRequiredFromFloors = 6; // за ДБН ліфт обов'язковий з 6 поверхів
    private const decimal SameBuildingDistanceDegrees = 0.0002m; // ~20 м

    private readonly IAppDbContext _db;
    private readonly IGeocoder _geocoder;

    public AddressService(IAppDbContext db, IGeocoder geocoder)
    {
        _db = db;
        _geocoder = geocoder;
    }

    public async Task<List<AddressDto>> GetAddresses(string? search, CancellationToken cancellationToken)
    {
        var query = _db.Addresses.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(a => a.Street.Contains(text) || (a.Street + " " + a.House).Contains(text));
        }
        var rows = await query
            .OrderBy(a => a.Street).ThenBy(a => a.House)
            .Select(a => new { Address = a, Usage = a.CustomerAddresses.Count })
            .ToListAsync(cancellationToken);
        return rows.Select(r => r.Address.ToDto(r.Usage)).ToList();
    }

    public async Task<Result<AddressDto>> CreateAddress(AddressSaveDto dto, CancellationToken cancellationToken)
    {
        var street = AddressNormalizer.NormalizeStreet(dto.Street);
        var house = AddressNormalizer.NormalizeHouse(dto.House);
        if (await FindByName(street, house, cancellationToken) != null)
            return Refusal.Conflict("Такий будинок уже є в довіднику адрес.");

        var built = await BuildNewAddress(street, house, dto, cancellationToken);
        if (built.Value is not { } address) return built.Refusal!;
        _db.Addresses.Add(address);
        await _db.SaveChangesAsync(cancellationToken);
        return address.ToDto(0);
    }

    public async Task<Result<AddressDto>> UpdateAddress(int id, AddressSaveDto dto, CancellationToken cancellationToken)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
                      ?? throw new NotFoundException("Адресу не знайдено.");
        var street = AddressNormalizer.NormalizeStreet(dto.Street);
        var house = AddressNormalizer.NormalizeHouse(dto.House);
        if (await FindByName(street, house, cancellationToken) is { } same && same.Id != id)
            return Refusal.Conflict("Такий будинок уже є в довіднику адрес.");
        address.Street = street;
        address.House = house;
        if (dto.Latitude.HasValue && dto.Longitude.HasValue)
        {
            address.Latitude = dto.Latitude.Value;
            address.Longitude = dto.Longitude.Value;
        }
        address.Floors = dto.Floors;
        address.HasLift = dto.HasLift ?? address.Floors >= LiftRequiredFromFloors;
        address.RiverBank = ValidRiverBank(dto.RiverBank) ?? DetectRiverBank(address.Latitude, address.Longitude);
        await _db.SaveChangesAsync(cancellationToken);

        var usage = await _db.CustomerAddresses.CountAsync(ca => ca.AddressId == id, cancellationToken);
        return address.ToDto(usage);
    }

    // Видалити можна лише будинок, яким ніхто не користується.
    public async Task<Refusal?> DeleteAddress(int id, CancellationToken cancellationToken)
    {
        var address = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == id, cancellationToken)
                      ?? throw new NotFoundException("Адресу не знайдено.");
        if (await _db.CustomerAddresses.AnyAsync(ca => ca.AddressId == id, cancellationToken))
            return Refusal.Conflict("Цю адресу використовують клієнти — видалити її не можна.");

        _db.Addresses.Remove(address);
        await _db.SaveChangesAsync(cancellationToken);
        return null;
    }

    // Знайти будинок за назвою (або поруч за координатами), інакше створити з геокодуванням.
    // Не зберігає зміни — це робить викликач разом з іншими даними. Created = true, якщо будинок новий.
    public async Task<Result<(Address Address, bool Created)>> FindOrCreate(string street, string house, CancellationToken cancellationToken)
    {
        var normalizedStreet = AddressNormalizer.NormalizeStreet(street);
        var normalizedHouse = AddressNormalizer.NormalizeHouse(house);

        // Якщо адреса вже є в БД — геокодер не викликаємо.
        var existing = await FindByName(normalizedStreet, normalizedHouse, cancellationToken);
        if (existing != null) return (existing, false);

        var geocoded = await _geocoder.Geocode(DefaultCity, normalizedStreet, normalizedHouse, cancellationToken);
        if (geocoded == null) return NotOnMap(normalizedStreet, normalizedHouse);
        // Та сама будівля могла бути записана інакше («Хрещатик» vs «вулиця Хрещатик») — шукаємо поруч з тим самим номером.
        var nearby = await FindNearby(normalizedHouse, geocoded, cancellationToken);
        if (nearby != null) return (nearby, false);

        var address = NewAddress(normalizedStreet, normalizedHouse, geocoded.Latitude, geocoded.Longitude, geocoded.Floors);
        _db.Addresses.Add(address);
        return (address, true);
    }

    private Task<Address?> FindByName(string street, string house, CancellationToken cancellationToken) =>
        _db.Addresses.FirstOrDefaultAsync(a => a.City == DefaultCity && a.Street == street && a.House == house, cancellationToken);

    private Task<Address?> FindNearby(string house, GeocodeResult point, CancellationToken cancellationToken) =>
        _db.Addresses.FirstOrDefaultAsync(a => a.House == house
            && Math.Abs(a.Latitude - point.Latitude) < SameBuildingDistanceDegrees
            && Math.Abs(a.Longitude - point.Longitude) < SameBuildingDistanceDegrees, cancellationToken);

    private static Refusal NotOnMap(string street, string house) => Refusal.BadRequest(
        $"Адресу «{street}, {house}» не знайдено на карті. Перевірте назву вулиці й номер будинку або вкажіть координати вручну в розділі «Адреси».");

    // Будинок з форми «Адреси»: координати з форми або з геокодера; решта — з форми або автоматично.
    private async Task<Result<Address>> BuildNewAddress(string street, string house, AddressSaveDto dto, CancellationToken cancellationToken)
    {
        decimal latitude, longitude;
        var floors = dto.Floors;
        if (dto.Latitude.HasValue && dto.Longitude.HasValue)
        {
            (latitude, longitude) = (dto.Latitude.Value, dto.Longitude.Value);
        }
        else
        {
            var geocoded = await _geocoder.Geocode(DefaultCity, street, house, cancellationToken);
            if (geocoded == null) return NotOnMap(street, house);
            (latitude, longitude) = (geocoded.Latitude, geocoded.Longitude);
            floors ??= geocoded.Floors;
        }

        var address = NewAddress(street, house, latitude, longitude, floors);
        if (dto.HasLift.HasValue) address.HasLift = dto.HasLift.Value;
        address.RiverBank = ValidRiverBank(dto.RiverBank) ?? address.RiverBank;
        return address;
    }

    private static Address NewAddress(string street, string house, decimal latitude, decimal longitude, int? floors) => new()
    {
        City = DefaultCity,
        Street = street,
        House = house,
        Latitude = Math.Round(latitude, 6),
        Longitude = Math.Round(longitude, 6),
        Floors = floors,
        HasLift = floors >= LiftRequiredFromFloors,
        RiverBank = DetectRiverBank(latitude, longitude),
    };

    private static string DetectRiverBank(decimal latitude, decimal longitude) =>
        RiverBankDetector.Detect((double)latitude, (double)longitude);

    private static string? ValidRiverBank(string? value) =>
        value is RiverBankDetector.Left or RiverBankDetector.Right ? value : null;
}
