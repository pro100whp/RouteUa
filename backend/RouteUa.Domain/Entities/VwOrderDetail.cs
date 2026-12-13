using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class VwOrderDetail
{
    public int OrderId { get; set; }

    public int BusinessId { get; set; }

    public DateOnly DeliveryDate { get; set; }

    public TimeOnly? WindowFrom { get; set; }

    public TimeOnly? WindowTo { get; set; }

    public string Source { get; set; } = null!;

    public int RetryNumber { get; set; }

    public string CustomerName { get; set; } = null!;

    public string CustomerPhone { get; set; } = null!;

    public string Street { get; set; } = null!;

    public string House { get; set; } = null!;

    public string? Apartment { get; set; }

    public int Floor { get; set; }

    public bool HasLift { get; set; }

    public string? RiverBank { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public decimal? TotalWeightKg { get; set; }

    public int? TotalItems { get; set; }

    public decimal? TotalPrice { get; set; }

    public string? StatusCode { get; set; }

    public string? StatusName { get; set; }
}
