using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Business
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string? Phone { get; set; }

    public string DepotAddress { get; set; } = null!;

    public decimal DepotLatitude { get; set; }

    public decimal DepotLongitude { get; set; }

    public int LiftFloorThreshold { get; set; }

    public decimal LiftWeightThresholdKg { get; set; }

    public decimal RatePerKm { get; set; }

    public decimal RatePerDelivery { get; set; }

    public decimal RatePerFloorOnFoot { get; set; }

    public decimal RatePerHour { get; set; }

    public decimal FuelPricePerLiter { get; set; }

    public int BalancePriority { get; set; }

    public bool AutoConfirmRoadEvents { get; set; }

    public decimal AutoConfirmMinConfidence { get; set; }

    public string? ApiKeyHash { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<AddressNote> AddressNotes { get; set; } = new List<AddressNote>();

    public virtual ICollection<Courier> Couriers { get; set; } = new List<Courier>();

    public virtual ICollection<Customer> Customers { get; set; } = new List<Customer>();

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<Product> Products { get; set; } = new List<Product>();

    public virtual ICollection<RoutePlan> RoutePlans { get; set; } = new List<RoutePlan>();

    public virtual ICollection<User> Users { get; set; } = new List<User>();

    public virtual ICollection<Vehicle> Vehicles { get; set; } = new List<Vehicle>();
}
