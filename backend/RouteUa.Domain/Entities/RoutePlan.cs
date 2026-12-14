using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RoutePlan
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public DateOnly PlanDate { get; set; }

    public string Status { get; set; } = null!;

    public int CreatedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public decimal? OptimizedKm { get; set; }

    public decimal? NaiveKm { get; set; }

    public decimal? EconomyKm { get; set; }

    public int? EconomySpreadPercent { get; set; }

    public string? SpreadReason { get; set; }

    public int? OptimizedMinutes { get; set; }

    public int? NaiveMinutes { get; set; }

    public decimal ManualKm { get; set; }

    public string? UndoSnapshot { get; set; }

    public virtual Business Business { get; set; } = null!;

    public virtual User CreatedByUser { get; set; } = null!;

    public virtual ICollection<RouteExplanation> RouteExplanations { get; set; } = new List<RouteExplanation>();

    public virtual ICollection<Route> Routes { get; set; } = new List<Route>();
}
