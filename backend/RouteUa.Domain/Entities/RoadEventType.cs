using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RoadEventType
{
    public int Id { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public virtual ICollection<RoadEvent> RoadEvents { get; set; } = new List<RoadEvent>();
}
