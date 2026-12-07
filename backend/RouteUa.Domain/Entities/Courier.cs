using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Courier
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public int? UserId { get; set; }

    public string FullName { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public TimeOnly DefaultShiftStart { get; set; }

    public TimeOnly DefaultShiftEnd { get; set; }

    public int? DefaultVehicleId { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual ICollection<AddressNote> AddressNotes { get; set; } = new List<AddressNote>();

    public virtual Business Business { get; set; } = null!;

    public virtual ICollection<CourierLocation> CourierLocations { get; set; } = new List<CourierLocation>();

    public virtual ICollection<CourierShift> CourierShifts { get; set; } = new List<CourierShift>();

    public virtual Vehicle? DefaultVehicle { get; set; }

    public virtual ICollection<Route> Routes { get; set; } = new List<Route>();

    public virtual User? User { get; set; }
}
