using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Order
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public int CustomerAddressId { get; set; }

    public DateOnly DeliveryDate { get; set; }

    public TimeOnly? WindowFrom { get; set; }

    public TimeOnly? WindowTo { get; set; }

    public string? Comment { get; set; }

    public string Source { get; set; } = null!;

    public string? TrackingToken { get; set; }

    public int? RetryOfOrderId { get; set; }

    public int RetryNumber { get; set; }

    public int? RecurringOrderId { get; set; }

    public bool IgnoreLightRule { get; set; }

    public int? ForcedCourierId { get; set; }

    public bool ExcludedFromPlan { get; set; }

    public string? DispatcherNote { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Courier? ForcedCourier { get; set; }

    public virtual RecurringOrder? RecurringOrder { get; set; }

    public virtual Order? RetryOfOrder { get; set; }

    public virtual ICollection<Order> InverseRetryOfOrder { get; set; } = new List<Order>();

    public virtual Business Business { get; set; } = null!;

    public virtual CustomerAddress CustomerAddress { get; set; } = null!;

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual ICollection<RouteExplanation> RouteExplanations { get; set; } = new List<RouteExplanation>();

    public virtual ICollection<RouteStop> RouteStops { get; set; } = new List<RouteStop>();
}
