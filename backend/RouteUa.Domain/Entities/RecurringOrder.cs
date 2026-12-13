using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RecurringOrder
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public int CustomerAddressId { get; set; }

    public string Frequency { get; set; } = null!;

    public int? IntervalDays { get; set; }

    public string? WeekDays { get; set; }

    public DateOnly StartDate { get; set; }

    public TimeOnly? WindowFrom { get; set; }

    public TimeOnly? WindowTo { get; set; }

    public string? Comment { get; set; }

    public bool IsActive { get; set; }

    public DateOnly? LastGeneratedDate { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Business Business { get; set; } = null!;

    public virtual CustomerAddress CustomerAddress { get; set; } = null!;

    public virtual ICollection<Order> Orders { get; set; } = new List<Order>();

    public virtual ICollection<RecurringOrderItem> RecurringOrderItems { get; set; } = new List<RecurringOrderItem>();
}
