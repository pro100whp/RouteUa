using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class VwOrderCurrentStatus
{
    public int OrderId { get; set; }

    public string StatusCode { get; set; } = null!;

    public string StatusName { get; set; } = null!;

    public DateTime ChangedAt { get; set; }
}
