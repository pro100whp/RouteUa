using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Business;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services;

// Налаштування поточного бізнесу: пороги правила «потрібен ліфт», режим розподілу маршрутів, тариф кур'єрів.
// Читати можуть власник і диспетчер, змінювати — лише власник (обмеження — в контролері).
public class BusinessSettingsService(IAppDbContext db, ICurrentUser currentUser)
{
    public async Task<BusinessSettingsDto> GetSettings(CancellationToken cancellationToken) =>
        ToDto(await FindBusiness(cancellationToken));

    public async Task<BusinessSettingsDto> SaveSettings(BusinessSettingsSaveDto dto, CancellationToken cancellationToken)
    {
        if (!BalanceModes.All.Contains(dto.BalanceMode))
            throw new BadRequestException("Режим розподілу має бути «Економія» (Economy) або «Рівномірно» (Balanced).");

        var business = await FindBusiness(cancellationToken);
        business.LiftFloorThreshold = dto.LiftFloorThreshold;
        business.LiftWeightThresholdKg = dto.LiftWeightThresholdKg;
        business.BalanceMode = dto.BalanceMode;
        business.RatePerKm = dto.RatePerKm;
        business.RatePerDelivery = dto.RatePerDelivery;
        business.RatePerHour = dto.RatePerHour;
        business.FuelPricePerLiter = dto.FuelPricePerLiter;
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
        new(b.Name, b.DepotAddress, b.LiftFloorThreshold, b.LiftWeightThresholdKg, b.BalanceMode, b.RatePerKm, b.RatePerDelivery, b.RatePerHour, b.FuelPricePerLiter);
}
