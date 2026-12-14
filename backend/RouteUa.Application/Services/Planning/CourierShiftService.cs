using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Planning;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.Planning;

// Блок «Хто працює» на сторінці «Планування»: зміни кур'єрів на дату (працює / з–до / машина).
// Якщо день кур'єра збігається з типовим (працює, типові години й машина) — запис у CourierShifts не потрібен,
// тож таблиця зберігає лише відхилення від звичного розкладу.
public class CourierShiftService(IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader)
{
    public async Task<List<CourierShiftDto>> GetShifts(DateOnly date, CancellationToken cancellationToken)
    {
        var days = await loader.LoadCourierDays(currentUser.GetBusinessId(), date, cancellationToken);
        return days.Select(d => new CourierShiftDto(d.CourierId, d.CourierName, d.IsWorking, d.Start, d.End, d.VehicleId, d.IsCustom)).ToList();
    }

    public async Task<Result<List<CourierShiftDto>>> SaveShifts(DateOnly date, List<CourierShiftSaveDto> dtos, CancellationToken cancellationToken)
    {
        if (date < KyivClock.Today) return Refusal.BadRequest("Зміни на минулу дату змінювати не можна.");
        if (dtos.Select(d => d.CourierId).Distinct().Count() != dtos.Count)
            return Refusal.BadRequest("Кожен кур'єр має бути в списку лише один раз.");

        var businessId = currentUser.GetBusinessId();
        var couriers = await db.Couriers.Where(c => c.BusinessId == businessId && c.IsActive).ToDictionaryAsync(c => c.Id, cancellationToken);
        var vehicles = await db.Vehicles.Where(v => v.BusinessId == businessId && v.IsActive).ToDictionaryAsync(v => v.Id, cancellationToken);
        if (dtos.Select(dto => CheckShift(dto, couriers, vehicles)).FirstOrDefault(r => r != null) is { } wrongShift) return wrongShift;
        var days = dtos.Select(dto => new CourierDay(dto.CourierId, couriers[dto.CourierId].FullName, dto.IsWorking,
            dto.StartTime!.Value, dto.EndTime!.Value, dto.VehicleId, true)).ToList();
        if (CheckVehicleConflicts(days, vehicles) is { } conflict) return conflict;

        var courierIds = couriers.Keys.ToList();
        var existing = await db.CourierShifts.Where(s => s.ShiftDate == date && courierIds.Contains(s.CourierId))
            .ToDictionaryAsync(s => s.CourierId, cancellationToken);
        foreach (var day in days)
            Apply(day, couriers[day.CourierId], existing.GetValueOrDefault(day.CourierId), date);

        await db.SaveChangesAsync(cancellationToken);
        return await GetShifts(date, cancellationToken);
    }

    // Перевірка одного рядка: кур'єр і машина цього бізнесу, початок раніше за кінець.
    private static Refusal? CheckShift(CourierShiftSaveDto dto, Dictionary<int, Courier> couriers, Dictionary<int, Vehicle> vehicles)
    {
        if (couriers.GetValueOrDefault(dto.CourierId) is not { } courier) return Refusal.BadRequest("Кур'єра не знайдено або його вимкнено.");
        var start = dto.StartTime!.Value;
        var end = dto.EndTime!.Value;
        if (start >= end)
            return Refusal.BadRequest($"{courier.FullName}: початок зміни ({start:HH\\:mm}) має бути раніше за кінець ({end:HH\\:mm}).");
        if (dto.VehicleId is { } vehicleId && !vehicles.ContainsKey(vehicleId))
            return Refusal.BadRequest($"{courier.FullName}: вибраний транспорт не знайдено або його вимкнено.");
        return null;
    }

    // Одна машина не може бути у двох кур'єрів одночасно.
    private static Refusal? CheckVehicleConflicts(List<CourierDay> days, Dictionary<int, Vehicle> vehicles)
    {
        var conflict = WorkingCouriers.FindVehicleConflict(days);
        if (conflict == null) return null;
        var (first, second) = conflict.Value;
        var vehicle = vehicles[first.VehicleId!.Value].Name;
        return Refusal.Conflict(
            $"«{vehicle}» призначено одночасно двом кур'єрам: {first.CourierName} ({first.Start:HH\\:mm}–{first.End:HH\\:mm}) " +
            $"і {second.CourierName} ({second.Start:HH\\:mm}–{second.End:HH\\:mm}). Одна машина не може бути у двох кур'єрів одночасно.");
    }

    // Збігається з типовим днем — запис видаляємо; інакше створюємо або оновлюємо.
    private void Apply(CourierDay day, Courier courier, CourierShift? shift, DateOnly date)
    {
        var isUsualDay = day.IsWorking && day.Start == courier.DefaultShiftStart && day.End == courier.DefaultShiftEnd
                         && day.VehicleId == courier.DefaultVehicleId;
        if (isUsualDay)
        {
            if (shift != null) db.CourierShifts.Remove(shift);
            return;
        }

        if (shift == null)
        {
            shift = new CourierShift { CourierId = courier.Id, ShiftDate = date };
            db.CourierShifts.Add(shift);
        }
        // Диспетчер змінив зміну вручну (наприклад, кур'єр повернувся) — позначка «вибув» більше не діє.
        if (shift.IsWorking != day.IsWorking || shift.EndTime != day.End) shift.DropReason = null;
        shift.IsWorking = day.IsWorking;
        shift.StartTime = day.Start;
        shift.EndTime = day.End;
        shift.VehicleId = day.VehicleId;
    }
}
