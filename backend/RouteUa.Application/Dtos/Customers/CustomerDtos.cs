using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Customers;

// --- Адреси = будинки (спільні для платформи) ---
public record AddressDto(
    int Id, string City, string Street, string House, decimal Latitude, decimal Longitude,
    int? Floors, bool HasLift, string? RiverBank, int CustomerAddressCount);

public class AddressSaveDto
{
    [Required(ErrorMessage = "Вкажіть вулицю")]
    [MaxLength(200, ErrorMessage = "Вулиця — до 200 символів")]
    public string Street { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть номер будинку")]
    [MaxLength(20, ErrorMessage = "Номер будинку — до 20 символів")]
    public string House { get; set; } = "";

    // Координати необов'язкові: якщо не задані — знайдемо через геокодер (Nominatim).
    [Range(-90, 90, ErrorMessage = "Широта — від -90 до 90")]
    public decimal? Latitude { get; set; }

    [Range(-180, 180, ErrorMessage = "Довгота — від -180 до 180")]
    public decimal? Longitude { get; set; }

    [Range(1, 200, ErrorMessage = "Поверховість — від 1 до 200")]
    public int? Floors { get; set; }

    // null = визначити автоматично (ліфт — якщо 6+ поверхів; берег — за координатами).
    public bool? HasLift { get; set; }
    public string? RiverBank { get; set; }
}

// --- Клієнти ---
public record CustomerListItemDto(int Id, string FullName, string Phone, string? Note, int AddressCount, string? DefaultAddress);

public record CustomerDto(int Id, string FullName, string Phone, string? Note, List<CustomerAddressDto> Addresses);

public class CustomerSaveDto
{
    [Required(ErrorMessage = "Вкажіть ім'я або назву клієнта")]
    [MaxLength(200, ErrorMessage = "Ім'я — до 200 символів")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть телефон клієнта")]
    public string Phone { get; set; } = "";

    [MaxLength(500, ErrorMessage = "Примітка — до 500 символів")]
    public string? Note { get; set; }
}

// Адреса клієнта: будинок + квартира/під'їзд/поверх (таблиця CustomerAddresses).
public record CustomerAddressDto(
    int Id, int AddressId, string Street, string House, string? RiverBank, bool HasLift,
    string? Label, string? Entrance, int Floor, string? Apartment, bool IsDefault, string FullText);

public class CustomerAddressSaveDto
{
    // Або вибрати наявний будинок (AddressId), або ввести вулицю й номер — будинок знайдемо/створимо.
    public int? AddressId { get; set; }
    public string? Street { get; set; }
    public string? House { get; set; }

    [MaxLength(50, ErrorMessage = "Мітка — до 50 символів")]
    public string? Label { get; set; }

    [MaxLength(10, ErrorMessage = "Під'їзд — до 10 символів")]
    public string? Entrance { get; set; }

    [Range(1, 200, ErrorMessage = "Поверх — від 1 до 200")]
    public int Floor { get; set; } = 1;

    [MaxLength(20, ErrorMessage = "Квартира — до 20 символів")]
    public string? Apartment { get; set; }

    public bool IsDefault { get; set; }
}
