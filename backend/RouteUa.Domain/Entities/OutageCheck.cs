using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class OutageCheck
{
    public int AddressId { get; set; }

    public DateOnly OutageDate { get; set; }

    public DateTime CheckedAt { get; set; }

    public string? Source { get; set; }

    public string? Error { get; set; }

    public virtual Address Address { get; set; } = null!;
}
