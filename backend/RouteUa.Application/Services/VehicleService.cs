using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services;

// Транспорт бізнесу (тип, місткість у кг і місцях). Видалення немає — деактивація.
public class VehicleService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public VehicleService(IAppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<VehicleDto>> GetVehicles(CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var vehicles = await _db.Vehicles
            .Include(v => v.VehicleType)
            .Where(v => v.BusinessId == businessId)
            .OrderByDescending(v => v.IsActive).ThenBy(v => v.Name)
            .ToListAsync(cancellationToken);
        return vehicles.Select(v => v.ToDto()).ToList();
    }

    public async Task<Result<VehicleDto>> CreateVehicle(VehicleSaveDto dto, CancellationToken cancellationToken)
    {
        // Нові записи завжди активні (DEFAULT 1 у БД); деактивація — окремим оновленням.
        var vehicle = new Vehicle { BusinessId = _currentUser.GetBusinessId(), IsActive = true };
        if (await ApplyFields(vehicle, dto, cancellationToken) is { } refusal) return refusal;
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync(cancellationToken);

        if (!dto.IsActive)
        {
            vehicle.IsActive = false;
            await _db.SaveChangesAsync(cancellationToken);
        }
        return vehicle.ToDto();
    }

    public async Task<Result<VehicleDto>> UpdateVehicle(int id, VehicleSaveDto dto, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id && v.BusinessId == businessId, cancellationToken)
                      ?? throw new NotFoundException("Транспорт не знайдено.");
        if (await ApplyFields(vehicle, dto, cancellationToken) is { } refusal) return refusal;
        vehicle.IsActive = dto.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return vehicle.ToDto();
    }

    private async Task<Refusal?> ApplyFields(Vehicle vehicle, VehicleSaveDto dto, CancellationToken cancellationToken)
    {
        var type = await _db.VehicleTypes.FirstOrDefaultAsync(t => t.Id == dto.VehicleTypeId, cancellationToken);
        if (type == null) return Refusal.BadRequest("Такого типу транспорту немає.");
        vehicle.VehicleType = type;
        vehicle.Name = dto.Name.Trim();
        vehicle.PlateNumber = string.IsNullOrWhiteSpace(dto.PlateNumber) ? null : dto.PlateNumber.Trim().ToUpperInvariant();
        vehicle.CapacityKg = dto.CapacityKg;
        vehicle.CapacitySeats = dto.CapacitySeats;
        vehicle.FuelPer100Km = dto.FuelPer100Km;
        return null;
    }
}
