using RouteUa.Domain.Entities;

namespace RouteUa.Application.Planning;

// День кур'єра: чи працює, з якої до якої години і яку машину йому призначили (null — будь-яку вільну).
// IsCustom = true — на цю дату є запис у CourierShifts; false — діє типова зміна з довідника кур'єрів.
public record CourierDay(int CourierId, string CourierName, bool IsWorking, TimeOnly Start, TimeOnly End, int? VehicleId, bool IsCustom,
    string? DropReason = null);   // вибув посеред дня: чому

// Транспорт, який можна видати кур'єрам (лише активний).
public record PlanningVehicle(int Id, string Name, decimal CapacityKg, int CapacitySeats, bool IsBicycle = false);

// Хто з кур'єрів працює в день планування, у які години і на якій машині. Чиста функція — без БД.
public static class WorkingCouriers
{
    // День кур'єра: запис CourierShifts на дату або, якщо його немає, типова зміна і «своя» машина.
    public static CourierDay DayOf(Courier courier, CourierShift? shift) => shift == null
        ? new CourierDay(courier.Id, courier.FullName, true, courier.DefaultShiftStart, courier.DefaultShiftEnd, courier.DefaultVehicleId, false)
        : new CourierDay(courier.Id, courier.FullName, shift.IsWorking, shift.StartTime, shift.EndTime, shift.VehicleId, true, shift.DropReason);

    // Зміни перетинаються в часі (одна машина не може бути у двох кур'єрів одночасно).
    public static bool Overlaps(CourierDay a, CourierDay b) => a.Start < b.End && b.Start < a.End;

    // Перша пара працюючих кур'єрів, яким призначено ту саму машину на час, що перетинається; null — конфліктів немає.
    public static (CourierDay First, CourierDay Second)? FindVehicleConflict(IReadOnlyList<CourierDay> days)
    {
        var withVehicle = days.Where(d => d.IsWorking && d.VehicleId != null).ToList();
        for (var i = 0; i < withVehicle.Count; i++)
        for (var j = i + 1; j < withVehicle.Count; j++)
            if (withVehicle[i].VehicleId == withVehicle[j].VehicleId && Overlaps(withVehicle[i], withVehicle[j]))
                return (withVehicle[i], withVehicle[j]);
        return null;
    }

    // Видає машини працюючим кур'єрам: спершу тим, кому призначено конкретну машину,
    // потім решті — найбільшу вільну. Кур'єр без вільної машини в план не потрапляє (про це — примітка).
    public static List<PlanningCourier> Resolve(IReadOnlyList<CourierDay> days, IReadOnlyList<PlanningVehicle> vehicles, List<PlanExplanation> notes)
    {
        var working = days.Where(d => d.IsWorking).OrderBy(d => d.CourierId).ToList();
        var taken = new List<(PlanningVehicle Vehicle, CourierDay Day)>();
        var result = new Dictionary<int, PlanningCourier>();

        bool IsFree(PlanningVehicle vehicle, CourierDay day) => !taken.Any(t => t.Vehicle.Id == vehicle.Id && Overlaps(t.Day, day));
        void Take(PlanningVehicle vehicle, CourierDay day)
        {
            taken.Add((vehicle, day));
            result[day.CourierId] = ToCourier(day, vehicle);
        }

        // 1) Кур'єри з призначеною машиною (у зміні на дату або типовою).
        foreach (var day in working.Where(d => d.VehicleId != null))
        {
            var vehicle = vehicles.FirstOrDefault(v => v.Id == day.VehicleId);
            if (vehicle != null && IsFree(vehicle, day)) Take(vehicle, day);
        }

        // 2) Решта — найбільша вільна машина.
        foreach (var day in working.Where(d => !result.ContainsKey(d.CourierId)))
        {
            var free = vehicles.OrderByDescending(v => v.CapacityKg).ThenBy(v => v.Id).FirstOrDefault(v => IsFree(v, day));
            if (free == null)
            {
                notes.Add(new PlanExplanation(ExplanationKinds.Capacity,
                    $"{day.CourierName} не задіяний: на {day.Start:HH\\:mm}–{day.End:HH\\:mm} немає вільного транспорту."));
                continue;
            }
            Take(free, day);
            if (day.VehicleId != null)
                notes.Add(new PlanExplanation(ExplanationKinds.Assignment,
                    $"{day.CourierName}: призначена машина недоступна (зайнята або неактивна) — видано «{free.Name}»."));
        }

        return working.Where(d => result.ContainsKey(d.CourierId)).Select(d => result[d.CourierId]).ToList();
    }

    public static PlanningCourier ToCourier(CourierDay day, PlanningVehicle vehicle) =>
        new(day.CourierId, day.CourierName, vehicle.Id, vehicle.Name, vehicle.CapacityKg, vehicle.CapacitySeats, day.Start, day.End,
            vehicle.IsBicycle ? PlanningCourier.BicycleTravelFactor : 1);
}
