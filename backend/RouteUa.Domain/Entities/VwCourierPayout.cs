using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class VwCourierPayout
{
    public int BusinessId { get; set; }

    public int CourierId { get; set; }

    public string CourierName { get; set; } = null!;

    public DateOnly PlanDate { get; set; }

    public decimal Km { get; set; }

    public int Deliveries { get; set; }

    public decimal Hours { get; set; }

    public int FloorsOnFoot { get; set; }

    public decimal Amount { get; set; }

    public bool IsPaid { get; set; }

    public DateTime? PaidAt { get; set; }
}
