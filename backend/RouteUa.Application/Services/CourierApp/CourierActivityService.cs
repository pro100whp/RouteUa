using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Courier;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.CourierApp;

// Нотатки кур'єрів до адрес і остання позиція кур'єра.
public class CourierActivityService(IAppDbContext db, ICurrentUser currentUser)
{
    // Нотатка до адреси («вхід з двору», «код 1234») — її побачать усі кур'єри цього бізнесу.
    // Додати можна лише до адреси, яка є в маршрутах цього кур'єра.
    public async Task<Result<AddressNoteDto>> AddNote(int addressId, AddressNoteCreateDto dto, CancellationToken cancellationToken)
    {
        var courierId = CourierAccess.RequireCourierId(currentUser);
        var text = dto.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return Refusal.BadRequest("Введіть текст нотатки.");

        var isMyAddress = await CourierAccess.MyRoutes(db, currentUser)
            .AnyAsync(r => r.RouteStops.Any(s => s.Order.CustomerAddress.AddressId == addressId), cancellationToken);
        if (!isMyAddress) throw new NotFoundException("Адресу не знайдено у ваших маршрутах.");

        var note = new AddressNote
        {
            AddressId = addressId,
            BusinessId = currentUser.GetBusinessId(),
            CourierId = courierId,
            Text = text,
            CreatedAt = DateTime.UtcNow,
        };
        db.AddressNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        var courierName = await db.Couriers.Where(c => c.Id == courierId).Select(c => c.FullName).FirstAsync(cancellationToken);
        return new AddressNoteDto(note.Id, note.Text, courierName, DateTime.SpecifyKind(note.CreatedAt, DateTimeKind.Utc));
    }

    // Остання позиція кур'єра. Зберігаємо, лише поки маршрут на сьогодні не завершено
    // (після завершення чи без маршруту — тихо ігноруємо: стежити за кур'єром поза роботою не можна).
    public async Task<Result<bool>> SaveLocation(CourierLocationDto dto, CancellationToken cancellationToken)
    {
        var courierId = CourierAccess.RequireCourierId(currentUser);
        var eventType = dto.EventType ?? CourierLocationEvents.Periodic;
        if (!CourierLocationEvents.FromApp.Contains(eventType))
            return Refusal.BadRequest("Невідомий тип позиції (очікується AppOpen або Periodic).");

        var today = KyivClock.Today;
        var routeInProgress = await CourierAccess.MyRoutes(db, currentUser)
            .AnyAsync(r => r.RoutePlan.PlanDate == today && r.ActualEnd == null, cancellationToken);
        if (!routeInProgress) return false;

        db.CourierLocations.Add(new CourierLocation
        {
            CourierId = courierId,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            RecordedAt = DateTime.UtcNow,
            EventType = eventType,
        });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
