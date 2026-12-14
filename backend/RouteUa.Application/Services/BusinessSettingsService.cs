using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Business;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services;

// Налаштування поточного бізнесу: пороги правила «потрібен ліфт», пріоритет рівномірності, тариф кур'єрів.
// Читати можуть власник і диспетчер, змінювати — лише власник (обмеження — в контролері).
public class BusinessSettingsService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<BusinessSettingsDto> GetSettings(CancellationToken cancellationToken) =>
        ToDto(await FindBusiness(cancellationToken));

    public async Task<BusinessSettingsDto> SaveSettings(BusinessSettingsSaveDto dto, CancellationToken cancellationToken)
    {
        var business = await FindBusiness(cancellationToken);
        business.LiftFloorThreshold = dto.LiftFloorThreshold;
        business.LiftWeightThresholdKg = dto.LiftWeightThresholdKg;
        business.BalancePriority = dto.BalancePriority;
        business.RatePerKm = dto.RatePerKm;
        business.RatePerDelivery = dto.RatePerDelivery;
        business.RatePerHour = dto.RatePerHour;
        business.RatePerFloorOnFoot = dto.RatePerFloorOnFoot;
        business.FuelPricePerLiter = dto.FuelPricePerLiter;
        business.AutoConfirmRoadEvents = dto.AutoConfirmRoadEvents;
        business.AutoConfirmMinConfidence = dto.AutoConfirmMinConfidence;
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(business);
    }

    private async Task<Business> FindBusiness(CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        return await db.Businesses.FirstOrDefaultAsync(b => b.Id == businessId, cancellationToken)
               ?? throw new NotFoundException("Бізнес не знайдено.");
    }

    private static BusinessSettingsDto ToDto(Business b) =>
        new(b.Name, b.DepotAddress, b.LiftFloorThreshold, b.LiftWeightThresholdKg, b.BalancePriority, b.RatePerKm, b.RatePerDelivery, b.RatePerHour, b.RatePerFloorOnFoot, b.FuelPricePerLiter,
            b.AutoConfirmRoadEvents, b.AutoConfirmMinConfidence);
}
