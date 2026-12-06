using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Vehicle
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public int VehicleTypeId { get; set; }

    public string Name { get; set; } = null!;

    public string? PlateNumber { get; set; }

    public decimal CapacityKg { get; set; }

    public int CapacitySeats { get; set; }

    public decimal? FuelPer100Km { get; set; }

    public bool IsActive { get; set; }

    public virtual Business Business { get; set; } = null!;

    public virtual ICollection<Route> Routes { get; set; } = new List<Route>();

    public virtual VehicleType VehicleType { get; set; } = null!;
}
