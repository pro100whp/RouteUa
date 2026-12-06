using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class VwPlanSaving
{
    public int RoutePlanId { get; set; }

    public int BusinessId { get; set; }

    public DateOnly PlanDate { get; set; }

    public decimal? NaiveKm { get; set; }

    public decimal? OptimizedKm { get; set; }

    public decimal? SavedKm { get; set; }

    public decimal? SavedPercent { get; set; }
}
