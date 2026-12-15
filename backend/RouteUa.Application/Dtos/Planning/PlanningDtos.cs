using System.ComponentModel.DataAnnotations;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Dtos.Outages;

namespace RouteUa.Application.Dtos.Planning;

// «Хто працює» на дату: рядок на кожного активного кур'єра.
// IsCustom = false — запису на дату немає, показано типову зміну кур'єра.
public record CourierShiftDto(int CourierId, string CourierName, bool IsWorking, TimeOnly StartTime, TimeOnly EndTime, int? VehicleId, bool IsCustom);

// Збереження зміни кур'єра на дату. VehicleId = null — будь-яка вільна машина.
public class CourierShiftSaveDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Виберіть кур'єра")]
    public int CourierId { get; set; }

    public bool IsWorking { get; set; }

    [Required(ErrorMessage = "Вкажіть початок зміни")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "Вкажіть кінець зміни")]
    public TimeOnly? EndTime { get; set; }

    public int? VehicleId { get; set; }
}

// Поставити замовлення в маршрут. CourierId = null — найкращий маршрут; Position (з 1) або AtEnd = true (в кінець), інакше — найкраще місце.
// IgnoreLight — нести пішки, якщо немає світла; Force — «Все одно зробити», навіть якщо порушено правило.
public class PlaceOrderDto
{
    public int? CourierId { get; set; }

    [Range(1, 500, ErrorMessage = "Позиція — від 1")]
    public int? Position { get; set; }

    public bool AtEnd { get; set; }
    public bool IgnoreLight { get; set; }
    public bool Force { get; set; }
}

public class PlaceManyDto
{
    [MinLength(1, ErrorMessage = "Виберіть хоча б одне замовлення")]
    public List<int> OrderIds { get; set; } = [];

    public bool IgnoreLight { get; set; }
}

public class OrderWindowDto
{
    public TimeOnly? From { get; set; }
    public TimeOnly? To { get; set; }
}

public class MoveToDateDto
{
    [MinLength(1, ErrorMessage = "Виберіть хоча б одне замовлення")]
    public List<int> OrderIds { get; set; } = [];

    [Required(ErrorMessage = "Вкажіть нову дату доставки")]
    public DateOnly? NewDate { get; set; }
}

// Message — що саме зроблено, для повідомлення диспетчеру.
public record PlanEditResultDto(string Message, PlanningDayDto Day);

// Куди можна поставити кожне замовлення чернетки (див. PlanOptionsService).
public record PlanOptionsDto(List<OrderOptionsDto> Orders);

// EarlierBlocked / LaterBlocked — чому не можна посунути зупинку на одну позицію (null — можна).
// Для нерозміщених: OnFoot — що буде, якщо ігнорувати правило світла; WindowHint — яке вікно допомогло б; Tomorrow — коли завтра світло.
public record OrderOptionsDto(int OrderId, List<CourierOptionDto> Couriers, string? EarlierBlocked, string? LaterBlocked,
    string? OnFoot, TimeOnly? HintFrom, TimeOnly? HintTo, string? WindowHint, string? Tomorrow);

public record CourierOptionDto(int CourierId, string CourierName, bool Fits, string Text);

// Усе для сторінки «Планування» на дату: склад, замовлення дня, план (якщо вже сформовано), дорожні події.
public record PlanningDayDto(
    DateOnly Date,
    DepotDto Depot,
    List<OrderListItemDto> Orders,
    RoutePlanDto? Plan,
    List<RoadEventMapDto> RoadEvents,
    List<OrderPowerDto> Power,    // лише замовлення, де потрібен ліфт, є відключення або графік невідомий
    OutageStatusDto Light,        // чи актуальні графіки світла (банер над картою)
    List<ManualDecisionDto> Decisions);   // лише замовлення з ручними рішеннями диспетчера

// Ручне рішення щодо замовлення: закріплено за кур'єром, «нести пішки», прибрано з плану.
public record ManualDecisionDto(int OrderId, int? ForcedCourierId, bool IgnoreLightRule, bool ExcludedFromPlan);

// Світло для замовлення на карті: «потрібен ліфт» (окремий значок) і графік відключень будинку на дату.
// IsUnknown — графіка немає, тож правило ліфта для замовлення не застосовано.
public record OrderPowerDto(int OrderId, bool NeedsLift, List<string> Outages, bool IsUnknown);

public record DepotDto(string Address, decimal Latitude, decimal Longitude);

public record RoutePlanDto(
    int Id,
    string Status,
    DateTime CreatedAt,
    decimal? NaiveKm,
    decimal? OptimizedKm,
    int? NaiveMinutes,
    int? OptimizedMinutes,
    decimal? SavedKmPercent,
    decimal? SavedFuelUah,   // економія пального в гривнях: зекономлені км × середня витрата машин плану × ціна літра
    string? SavingNote,      // з чого складається різниця з «наївним» планом (рівномірність, правила, ручні зміни)
    string? UndoAction,      // остання ручна дія, яку можна скасувати
    PlanBalanceDto Balance,
    List<PlanRouteDto> Routes,
    List<IdleCourierDto> IdleCouriers,
    List<int> UnplacedOrderIds,
    List<PlanExplanationDto> Explanations,
    bool CanRecall);         // відправлений план можна повернути в чернетку: жоден кур'єр ще не почав маршрут

// Рівномірність плану: середнє завантаження змін і розкид (найбільше − найменше), %.
// EconomyKm / EconomySpreadPercent — яким був план «мінімум км» до вирівнювання: різниця км — ціна рівномірності.
// Warning — чому розкид більший за 20 % (null — усе гаразд).
public record PlanBalanceDto(int AveragePercent, int SpreadPercent, decimal? EconomyKm, int? EconomySpreadPercent, decimal? PriceKm, string? Warning);

// Кур'єр на зміні без маршруту: чому і чи міг би він щось узяти (тоді його 0 % входить у розкид).
public record IdleCourierDto(int CourierId, string CourierName, string VehicleName, decimal CapacityKg, int CapacitySeats,
    TimeOnly ShiftStart, TimeOnly ShiftEnd, string Reason, bool CanServe);

public record PlanRouteDto(
    int Id,
    int CourierId,
    string CourierName,
    string VehicleName,
    decimal CapacityKg,
    int CapacitySeats,
    decimal LoadKg,
    int LoadSeats,
    int LoadPercent,             // заповненість транспорту в найважчому рейсі: більше з двох — за вагою чи за місцями
    DateTime? PlannedStart,
    DateTime? PlannedEnd,
    decimal? PlannedKm,
    TimeOnly ShiftStart,         // зміна кур'єра в цей день
    TimeOnly ShiftEnd,
    int ShiftUsagePercent,       // завантаження зміни: робочий час (без очікування) / тривалість зміни
    int WaitMinutes,             // скільки хвилин кур'єр чекає (вікна клієнтів, світло)
    int Trips,                   // скільки рейсів зі складу
    DateTime? ActualStart,       // факт від кур'єра (київський час); ActualEnd не null — маршрут завершено
    DateTime? ActualEnd,
    CourierPositionDto? LastPosition,   // остання позиція кур'єра за день (для карти «5 хв тому»)
    List<PlanStopDto> Stops,
    string? DropNote);           // «вибув о 12:30: зламалась машина» — кур'єр більше не їздить сьогодні

public record PlanStopDto(
    int Id,
    int Sequence,
    int OrderId,
    string CustomerName,
    string CustomerPhone,
    string AddressText,
    decimal Latitude,
    decimal Longitude,
    DateTime? PlannedArrival,
    int ServiceMinutes,
    bool NeedsLift,
    bool NoPowerWarning,
    TimeOnly? WindowFrom,
    TimeOnly? WindowTo,
    decimal WeightKg,
    int Floor,
    string? StatusCode,          // поточний статус замовлення: Planned, Arrived (кур'єр на місці), Delivered, Failed
    DateTime? ActualArrival,
    int WaitMinutes,             // чекає на місці до початку вікна або ввімкнення світла
    bool ReloadBefore,           // перед цією зупинкою — заїзд на склад за новою партією
    string? ManualNote);         // «вручну» / «вручну, всупереч правилу: …» (null — так вирішив алгоритм)

// RouteStopId = null — пояснення до плану загалом.
public record PlanExplanationDto(int Id, string Kind, string Text, int? RouteStopId, int? OrderId, int? CourierId);

public record RoadEventMapDto(int Id, string TypeName, string LocationText, string Severity, decimal Latitude, decimal Longitude, string Source);

// Лінія маршруту для карти: [[широта, довгота], …]. IsRoad = false — прямі відрізки (OSRM недоступний).
public record RouteLineDto(List<double[]> Points, bool IsRoad);

// «Перепланувати залишок дня»: кур'єри, які вибули сьогодні (їхня зміна закінчується зараз, зупинки передаються іншим).
public class ReplanDto
{
    public List<int> DroppedCourierIds { get; set; } = [];

    // Чому вибули (якщо диспетчер указав) — для пояснення і картки кур'єра.
    public string? DropReason { get; set; }
}

// «⋯ → Кур'єр вибув»: причина і чи одразу передати його зупинки іншим.
public class DropCourierDto
{
    [Required(ErrorMessage = "Виберіть причину"), StringLength(200, ErrorMessage = "Причина — до 200 символів")]
    public string Reason { get; set; } = "";

    public bool Replan { get; set; }
}
