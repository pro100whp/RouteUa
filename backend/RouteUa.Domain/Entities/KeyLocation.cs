using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class KeyLocation
{
    public int Id { get; set; }

    public string Name { get; set; } = null!;

    public string Kind { get; set; } = null!;

    public decimal Latitude { get; set; }

    public decimal Longitude { get; set; }

    public string? Aliases { get; set; }

    public virtual ICollection<RoadEvent> RoadEvents { get; set; } = new List<RoadEvent>();
}
