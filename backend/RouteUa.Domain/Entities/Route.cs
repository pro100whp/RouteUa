using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Route
{
    public int Id { get; set; }

    public int RoutePlanId { get; set; }

    public int CourierId { get; set; }

    public int VehicleId { get; set; }

    public DateTime? PlannedStart { get; set; }

    public DateTime? PlannedEnd { get; set; }

    public decimal? PlannedKm { get; set; }

    public DateTime? ActualStart { get; set; }

    public DateTime? ActualEnd { get; set; }

    public decimal? ActualKm { get; set; }

    public virtual Courier Courier { get; set; } = null!;

    public virtual CourierPayout? CourierPayout { get; set; }

    public virtual RoutePlan RoutePlan { get; set; } = null!;

    public virtual ICollection<RouteStop> RouteStops { get; set; } = new List<RouteStop>();

    public virtual Vehicle Vehicle { get; set; } = null!;
}
