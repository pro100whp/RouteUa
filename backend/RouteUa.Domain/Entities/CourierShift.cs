using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class CourierShift
{
    public int Id { get; set; }

    public int CourierId { get; set; }

    public DateOnly ShiftDate { get; set; }

    public TimeOnly StartTime { get; set; }

    public TimeOnly EndTime { get; set; }

    public int? VehicleId { get; set; }

    public bool IsWorking { get; set; }

    public string? DropReason { get; set; }

    public virtual Courier Courier { get; set; } = null!;

    public virtual Vehicle? Vehicle { get; set; }
}
