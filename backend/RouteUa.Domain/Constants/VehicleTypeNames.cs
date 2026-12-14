namespace RouteUa.Domain.Constants;

// Назви типів транспорту з довідника VehicleTypes, від яких залежить логіка.
public static class VehicleTypeNames
{
    public const string Bicycle = "Велосипед";   // їде повільніше за авто (див. PlanningCourier.TravelFactor)
}
