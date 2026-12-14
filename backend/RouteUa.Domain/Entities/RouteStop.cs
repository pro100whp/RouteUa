using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RouteStop
{
    public int Id { get; set; }

    public int RouteId { get; set; }

    public int OrderId { get; set; }

    public int Sequence { get; set; }

    public DateTime? PlannedArrival { get; set; }

    public DateTime? ActualArrival { get; set; }

    public int ServiceMinutes { get; set; }

    public bool NeedsLift { get; set; }

    public bool NoPowerWarning { get; set; }

    public int WaitMinutes { get; set; }

    public bool ReloadBefore { get; set; }

    public string? ManualNote { get; set; }

    public decimal? DeliveredLatitude { get; set; }

    public decimal? DeliveredLongitude { get; set; }

    public DateTime? NotifiedAt { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual Route Route { get; set; } = null!;

    public virtual ICollection<RouteExplanation> RouteExplanations { get; set; } = new List<RouteExplanation>();
}
