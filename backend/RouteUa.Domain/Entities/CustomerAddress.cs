using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class CustomerAddress
{
    public int Id { get; set; }

    public int CustomerId { get; set; }

    public int AddressId { get; set; }

    public string? Label { get; set; }

    public string? Entrance { get; set; }

    public int Floor { get; set; }

    public string? Apartment { get; set; }

    public bool IsDefault { get; set; }

    public virtual Address Address { get; set; } = null!;

    public virtual Customer Customer { get; set; } = null!;

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();
}
