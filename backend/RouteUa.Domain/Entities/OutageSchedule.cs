using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class OutageSchedule
{
    public int Id { get; set; }

    public int AddressId { get; set; }

    public DateOnly OutageDate { get; set; }

    public TimeOnly OffFrom { get; set; }

    public TimeOnly OffTo { get; set; }

    public string Source { get; set; } = null!;

    public DateTime FetchedAt { get; set; }

    public virtual Address Address { get; set; } = null!;
}
