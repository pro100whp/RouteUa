using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Business;

// Налаштування бізнесу (сторінка «Налаштування», власник): пороги «потрібен ліфт», режим розподілу, тариф кур'єрів.
public record BusinessSettingsDto(
    string Name,
    string DepotAddress,
    int LiftFloorThreshold,
    decimal LiftWeightThresholdKg,
    string BalanceMode,
    decimal RatePerKm,
    decimal RatePerDelivery,
    decimal RatePerHour,
    decimal FuelPricePerLiter);   // ціна пального, грн/л — для звіту «Економія»

public class BusinessSettingsSaveDto
{
    [Range(1, 50, ErrorMessage = "Поверх для правила ліфта — від 1 до 50")]
    public int LiftFloorThreshold { get; set; }

    [Range(0, 1000, ErrorMessage = "Вага для правила ліфта — від 0 до 1000 кг")]
    public decimal LiftWeightThresholdKg { get; set; }

    [Required(ErrorMessage = "Виберіть режим розподілу")]
    public string BalanceMode { get; set; } = "";

    [Range(0, 100000, ErrorMessage = "Ставка за км — від 0")]
    public decimal RatePerKm { get; set; }

    [Range(0, 100000, ErrorMessage = "Ставка за доставку — від 0")]
    public decimal RatePerDelivery { get; set; }

    [Range(0, 100000, ErrorMessage = "Ставка за годину — від 0")]
    public decimal RatePerHour { get; set; }

    [Range(0, 1000, ErrorMessage = "Ціна пального — від 0 до 1000 грн/л")]
    public decimal FuelPricePerLiter { get; set; }
}
