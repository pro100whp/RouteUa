using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Common;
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

    public async Task<Result<CourierDto>> CreateCourier(CourierSaveDto dto, CancellationToken cancellationToken)
    {
        // Нові записи завжди активні: IsActive має в БД DEFAULT 1, і EF не відправляє false при вставці.
        var courier = new Courier { BusinessId = _currentUser.GetBusinessId(), IsActive = true };
        if (await Apply(courier, dto, cancellationToken) is { } refusal) return refusal;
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

    public async Task<Result<CourierDto>> UpdateCourier(int id, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        var courier = await FindCourier(id, cancellationToken);
        if (await Apply(courier, dto, cancellationToken) is { } refusal) return refusal;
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

    // Переносить поля форми в кур'єра; null — усе гаразд, інакше причина, чому зберегти не можна.
    private async Task<Refusal?> Apply(Courier courier, CourierSaveDto dto, CancellationToken cancellationToken) =>
        ApplyFields(courier, dto)
        ?? await ApplySchedule(courier, dto, cancellationToken)
        ?? await ApplyAccount(courier, dto, cancellationToken);

    private static Refusal? ApplyFields(Courier courier, CourierSaveDto dto)
    {
        if (PhoneNormalizer.Normalize(dto.Phone) is not { } phone)
            return Refusal.BadRequest("Телефон кур'єра має бути у форматі +380XXXXXXXXX.");
        courier.FullName = dto.FullName.Trim();
        courier.Phone = phone;
        if (courier.User != null)
        {
            courier.User.FullName = courier.FullName;
            courier.User.Phone = courier.Phone;
        }
        return null;
    }

    // Типова зміна і машина кур'єра. Машина — лише активна і цього ж бізнесу.
    private async Task<Refusal?> ApplySchedule(Courier courier, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        if (dto.DefaultShiftStart >= dto.DefaultShiftEnd)
            return Refusal.BadRequest("Початок типової зміни має бути раніше за її кінець.");
        courier.DefaultShiftStart = dto.DefaultShiftStart;
        courier.DefaultShiftEnd = dto.DefaultShiftEnd;

        var vehicle = dto.DefaultVehicleId is not { } vehicleId ? null
            : await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == vehicleId && v.BusinessId == courier.BusinessId && v.IsActive, cancellationToken);
        if (dto.DefaultVehicleId != null && vehicle == null)
            return Refusal.BadRequest("Вибраний транспорт не знайдено або його вимкнено.");
        courier.DefaultVehicleId = dto.DefaultVehicleId;
        courier.DefaultVehicle = vehicle;
        return null;
    }

    // Вимкнений кур'єр не повинен входити в застосунок — вимикаємо і його обліковий запис.
    private static void SetActive(Courier courier, bool isActive)
    {
        courier.IsActive = isActive;
        if (courier.User != null) courier.User.IsActive = isActive;
    }

    // Створює обліковий запис кур'єра або змінює логін/пароль наявного.
    private async Task<Refusal?> ApplyAccount(Courier courier, CourierSaveDto dto, CancellationToken cancellationToken)
    {
        var login = dto.Login?.Trim();
        if (string.IsNullOrEmpty(login)) return null; // без облікового запису — лише довідник

        var hasPassword = !string.IsNullOrEmpty(dto.Password);
        if (hasPassword && dto.Password!.Length < MinPasswordLength)
            return Refusal.BadRequest($"Пароль — щонайменше {MinPasswordLength} символів.");

        if (await _db.Users.AnyAsync(u => u.Login == login && u.Id != courier.UserId, cancellationToken))
            return Refusal.Conflict("Такий логін уже зайнятий.");

        if (courier.User == null)
        {
            if (!hasPassword) return Refusal.BadRequest("Щоб створити обліковий запис кур'єра, задайте пароль.");
            courier.User = await NewCourierUser(courier, cancellationToken);
        }

        courier.User.Login = login;
        if (hasPassword) courier.User.PasswordHash = _passwordHasher.Hash(dto.Password!);
        return null;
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
