using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class CourierLocation
{
    public long Id { get; set; }

    public int CourierId { get; set; }

    public DateTime RecordedAt { get; set; }

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public string EventType { get; set; } = null!;

    public virtual Courier Courier { get; set; } = null!;
}
