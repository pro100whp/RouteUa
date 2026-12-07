using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services;

// Кур'єри бізнесу. Видалення немає: кур'єра деактивують (IsActive = false), бо на нього посилаються маршрути.
// Кур'єр може мати обліковий запис (Users, роль Courier) для входу в застосунок — зв'язок 1:1.
public class CourierService
{
    private const int MinPasswordLength = 6;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IPasswordHasher _passwordHasher;

    public CourierService(IAppDbContext db, ICurrentUser currentUser, IPasswordHasher passwordHasher)
    {
        _db = db;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
    }

    public async Task<List<CourierDto>> GetCouriers(CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var couriers = await _db.Couriers
            .Include(c => c.User).Include(c => c.DefaultVehicle)
            .Where(c => c.BusinessId == businessId)
            .OrderByDescending(c => c.IsActive).ThenBy(c => c.FullName)
            .ToListAsync(cancellationToken);
        return couriers.Select(c => c.ToDto()).ToList();
    }

    public async Task<CourierDto> CreateCourier(CourierSaveDto dto, CancellationToken cancellationToken)
    {
        // Нові записи завжди активні: IsActive має в БД DEFAULT 1, і EF не відправляє false при вставці.
        var courier = new Courier { BusinessId = _currentUser.GetBusinessId(), IsActive = true };
        ApplyFields(courier, dto);
        await ApplySchedule(courier, dto, cancellationToken);
        await ApplyAccount(courier, dto, cancellationToken);
        _db.Couriers.Add(courier);
        await _db.SaveChangesAsync(cancellationToken);

        // Деактивація при створенні — окремим оновленням (див. коментар вище).
        if (!dto.IsActive)
        {
            SetActive(courier, false);
            await _db.SaveChangesAsync(cancellationToken);
        }
        return courier.ToDto();
    }

    public async Task<CourierDto> UpdateCourier(int id, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        var courier = await FindCourier(id, cancellationToken);
        ApplyFields(courier, dto);
        await ApplySchedule(courier, dto, cancellationToken);
        await ApplyAccount(courier, dto, cancellationToken);
        SetActive(courier, dto.IsActive);
        await _db.SaveChangesAsync(cancellationToken);
        return courier.ToDto();
    }

    private async Task<Courier> FindCourier(int id, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        return await _db.Couriers.Include(c => c.User).Include(c => c.DefaultVehicle)
                   .FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == businessId, cancellationToken)
               ?? throw new NotFoundException("Кур'єра не знайдено.");
    }

    private static void ApplyFields(Courier courier, CourierSaveDto dto)
    {
        courier.FullName = dto.FullName.Trim();
        courier.Phone = PhoneNormalizer.Normalize(dto.Phone)
                        ?? throw new BadRequestException("Телефон кур'єра має бути у форматі +380XXXXXXXXX.");
        if (courier.User != null)
        {
            courier.User.FullName = courier.FullName;
            courier.User.Phone = courier.Phone;
        }
    }

    // Типова зміна і машина кур'єра. Машина — лише активна і цього ж бізнесу.
    private async Task ApplySchedule(Courier courier, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        if (dto.DefaultShiftStart >= dto.DefaultShiftEnd)
            throw new BadRequestException("Початок типової зміни має бути раніше за її кінець.");
        courier.DefaultShiftStart = dto.DefaultShiftStart;
        courier.DefaultShiftEnd = dto.DefaultShiftEnd;

        courier.DefaultVehicleId = dto.DefaultVehicleId;
        courier.DefaultVehicle = dto.DefaultVehicleId is not { } vehicleId ? null
            : await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId && v.BusinessId == courier.BusinessId && v.IsActive, cancellationToken)
              ?? throw new BadRequestException("Вибраний транспорт не знайдено або його вимкнено.");
    }

    // Вимкнений кур'єр не повинен входити в застосунок — вимикаємо і його обліковий запис.
    private static void SetActive(Courier courier, bool isActive)
    {
        courier.IsActive = isActive;
        if (courier.User != null) courier.User.IsActive = isActive;
    }

    // Створює обліковий запис кур'єра або змінює логін/пароль наявного.
    private async Task ApplyAccount(Courier courier, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        var login = dto.Login?.Trim();
        if (string.IsNullOrEmpty(login)) return; // без облікового запису — лише довідник

        var hasPassword = !string.IsNullOrEmpty(dto.Password);
        if (hasPassword && dto.Password!.Length < MinPasswordLength)
            throw new BadRequestException($"Пароль — щонайменше {MinPasswordLength} символів.");

        if (courier.User == null)
        {
            if (!hasPassword) throw new BadRequestException("Щоб створити обліковий запис кур'єра, задайте пароль.");
            courier.User = await NewCourierUser(courier, cancellationToken);
        }

        courier.User.Login = login;
        if (hasPassword) courier.User.PasswordHash = _passwordHasher.Hash(dto.Password!);
    }

    private async Task<User> NewCourierUser(Courier courier, CancellationToken cancellationToken)
    {
        var courierRoleId = await _db.Roles.Where(r => r.Code == RoleCodes.Courier).Select(r => r.Id).FirstAsync(cancellationToken);
        return new User
        {
            BusinessId = courier.BusinessId,
            RoleId = courierRoleId,
            FullName = courier.FullName,
            Phone = courier.Phone,
            IsActive = true,
        };
    }
}
