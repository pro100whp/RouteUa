using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RouteExplanation
{
    public int Id { get; set; }

    public int RoutePlanId { get; set; }

    public int? RouteStopId { get; set; }

    public int? OrderId { get; set; }

    public int? CourierId { get; set; }

    public string Kind { get; set; } = null!;

    public string Text { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual Courier? Courier { get; set; }

    public virtual Order? Order { get; set; }

    public virtual RoutePlan RoutePlan { get; set; } = null!;

    public virtual RouteStop? RouteStop { get; set; }
}
