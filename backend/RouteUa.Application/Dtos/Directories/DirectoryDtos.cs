using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Directories;

// DTO довідників бізнесу: кур'єри, транспорт, товари, а також прості списки для випадаючих меню.

// Елемент простого довідника (тип транспорту, статус замовлення).
public record LookupDto(int Id, string Code, string Name);

// --- Кур'єри ---
// DefaultShiftStart/End і DefaultVehicleId — типовий робочий день (діє, якщо на дату немає окремої зміни).
public record CourierDto(int Id, string FullName, string Phone, bool IsActive, string? Login,
    TimeOnly DefaultShiftStart, TimeOnly DefaultShiftEnd, int? DefaultVehicleId, string? DefaultVehicleName);

public class CourierSaveDto
{
    [Required(ErrorMessage = "Вкажіть ім'я кур'єра")]
    [MaxLength(200, ErrorMessage = "Ім'я — до 200 символів")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Вкажіть телефон кур'єра")]
    public string Phone { get; set; } = "";

    public bool IsActive { get; set; } = true;

    // Обліковий запис для застосунку кур'єра (необов'язково). Пароль — лише коли створюємо/змінюємо.
    [MaxLength(100, ErrorMessage = "Логін — до 100 символів")]
    public string? Login { get; set; }

    public string? Password { get; set; }

    // Типова зміна (за замовчуванням 09:00–18:00) і машина, на якій кур'єр зазвичай їздить.
    public TimeOnly DefaultShiftStart { get; set; } = new(9, 0);
    public TimeOnly DefaultShiftEnd { get; set; } = new(18, 0);
    public int? DefaultVehicleId { get; set; }
}

// --- Транспорт ---
public record VehicleDto(
    int Id, int VehicleTypeId, string VehicleTypeName, string Name, string? PlateNumber,
    decimal CapacityKg, int CapacitySeats, decimal? FuelPer100Km, bool IsActive);

public class VehicleSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть тип транспорту")]
    public int VehicleTypeId { get; set; }

    [Required(ErrorMessage = "Вкажіть назву транспорту")]
    [MaxLength(100, ErrorMessage = "Назва — до 100 символів")]
    public string Name { get; set; } = "";

    [MaxLength(20, ErrorMessage = "Номерний знак — до 20 символів")]
    public string? PlateNumber { get; set; }

    [Range(0.1, 50000, ErrorMessage = "Місткість (кг) має бути більшою за 0")]
    public decimal CapacityKg { get; set; }

    [Range(1, 10000, ErrorMessage = "Місткість (місць) має бути щонайменше 1")]
    public int CapacitySeats { get; set; }

    [Range(0, 100, ErrorMessage = "Витрата пального — від 0 до 100 л/100 км")]
    public decimal? FuelPer100Km { get; set; }

    public bool IsActive { get; set; } = true;
}

// --- Товари ---
public record ProductDto(int Id, string Name, decimal UnitWeightKg, decimal Price, bool IsActive);

public class ProductSaveDto
{
    [Required(ErrorMessage = "Вкажіть назву товару")]
    [MaxLength(200, ErrorMessage = "Назва — до 200 символів")]
    public string Name { get; set; } = "";

    [Range(0, 10000, ErrorMessage = "Вага одиниці — від 0 до 10000 кг")]
    public decimal UnitWeightKg { get; set; }

    [Range(0, 1000000, ErrorMessage = "Ціна не може бути від'ємною")]
    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;
}
