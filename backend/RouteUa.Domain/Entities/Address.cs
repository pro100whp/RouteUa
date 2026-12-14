using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Address
{
    public int Id { get; set; }

    public string City { get; set; } = null!;

    public string Street { get; set; } = null!;

    public string House { get; set; } = null!;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public int? Floors { get; set; }

    public bool HasLift { get; set; }

    public string? RiverBank { get; set; }

    public string? OutageGroup { get; set; }

    public DateTime? OutageGroupCheckedAt { get; set; }

    public virtual ICollection<AddressNote> AddressNotes { get; set; } = new List<AddressNote>();

    public virtual ICollection<CustomerAddress> CustomerAddresses { get; set; } = new List<CustomerAddress>();

    public virtual ICollection<OutageCheck> OutageChecks { get; set; } = new List<OutageCheck>();

    public virtual ICollection<OutageSchedule> OutageSchedules { get; set; } = new List<OutageSchedule>();
}
