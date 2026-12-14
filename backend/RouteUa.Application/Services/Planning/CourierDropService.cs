using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Planning;
using RouteUa.Application.Interfaces;

namespace RouteUa.Application.Services.Planning;

// «⋯ → Кур'єр вибув (захворів / зламалась машина)» на картці кур'єра («Сьогодні», «Планування»).
// Зміна кур'єра закінчується зараз; якщо диспетчер погодився — його зупинки одразу отримують інші:
// план у чернетці — перебудовується, відправлений сьогоднішній — «перепланувати залишок дня».
public class CourierDropService(
    IAppDbContext db, ICurrentUser currentUser, PlanningDataLoader loader, PlanningService planning, ReplanService replan, PlanningQueryService query)
{
    public async Task<Result<PlanningDayDto>> Drop(DateOnly date, int courierId, DropCourierDto dto, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        var reason = dto.Reason.Trim();
        if (date < KyivClock.Today) return Refusal.BadRequest("Змінити минулий день не можна.");

        var day = (await loader.LoadCourierDays(businessId, date, cancellationToken)).FirstOrDefault(d => d.CourierId == courierId);
        if (day == null) return Refusal.BadRequest("Кур'єра не знайдено або його вимкнено.");
        var status = await db.RoutePlans.Where(p => p.BusinessId == businessId && p.PlanDate == date)
            .OrderByDescending(p => p.Id).Select(p => p.Status).FirstOrDefaultAsync(cancellationToken);
        var isSent = status != null && status != PlanningService.DraftStatus;
        if (isSent && date != KyivClock.Today)
            return Refusal.Conflict("План на цю дату вже відправлено. Спершу натисніть «Повернути в чернетку», потім позначте кур'єра.");

        if (isSent && dto.Replan)
            return await replan.Replan(date, new ReplanDto { DroppedCourierIds = [courierId], DropReason = reason }, cancellationToken);

        await ReplanService.EndShift(db, day, date, TimeOnly.FromDateTime(KyivClock.Now), reason, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return status != null && dto.Replan
            ? await planning.BuildPlan(date, resetManual: false, cancellationToken)
            : await query.GetDay(date, cancellationToken);
    }
}
