using System.ComponentModel.DataAnnotations;

namespace RouteUa.Application.Dtos.Business;

public record BusinessSettingsDto(
    string Name,
    string DepotAddress,
    int LiftFloorThreshold,
    decimal LiftWeightThresholdKg,
    int BalancePriority,
    decimal RatePerKm,
    decimal RatePerDelivery,
    decimal RatePerHour,
    decimal RatePerFloorOnFoot,
    decimal FuelPricePerLiter,
    bool AutoConfirmRoadEvents,
    decimal AutoConfirmMinConfidence);

public class BusinessSettingsSaveDto
{
    [Range(1, 50, ErrorMessage = "Поверх для правила ліфта — від 1 до 50")]
    public int LiftFloorThreshold { get; set; }

    [Range(0, 1000, ErrorMessage = "Вага для правила ліфта — від 0 до 1000 кг")]
    public decimal LiftWeightThresholdKg { get; set; }

    [Range(0, 100, ErrorMessage = "Пріоритет рівномірності — від 0 до 100")]
    public int BalancePriority { get; set; }

    [Range(0, 100000, ErrorMessage = "Ставка за км — від 0")]
    public decimal RatePerKm { get; set; }

    [Range(0, 100000, ErrorMessage = "Ставка за доставку — від 0")]
    public decimal RatePerDelivery { get; set; }

    [Range(0, 100000, ErrorMessage = "Ставка за годину — від 0")]
    public decimal RatePerHour { get; set; }

    [Range(0, 100000, ErrorMessage = "Надбавка за поверх — від 0")]
    public decimal RatePerFloorOnFoot { get; set; }

    [Range(0, 1000, ErrorMessage = "Ціна пального — від 0 до 1000 грн/л")]
    public decimal FuelPricePerLiter { get; set; }

    public bool AutoConfirmRoadEvents { get; set; } = true;

    [Range(0, 1, ErrorMessage = "Поріг впевненості ШІ — від 0 до 100%")]
    public decimal AutoConfirmMinConfidence { get; set; } = 0.8m;
}
