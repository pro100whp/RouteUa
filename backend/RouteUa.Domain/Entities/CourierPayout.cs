using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class CourierPayout
{
    public int Id { get; set; }

    public int RouteId { get; set; }

    public decimal Amount { get; set; }

    public decimal Km { get; set; }

    public int Deliveries { get; set; }

    public decimal Hours { get; set; }

    public int FloorsOnFoot { get; set; }

    public bool IsPaid { get; set; }

    public DateTime? PaidAt { get; set; }

    public virtual Route Route { get; set; } = null!;
}
