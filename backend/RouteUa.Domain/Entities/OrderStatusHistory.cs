using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class OrderStatusHistory
{
    public int Id { get; set; }

    public int OrderId { get; set; }

    public int OrderStatusId { get; set; }

    public DateTime ChangedAt { get; set; }

    public int? ChangedByUserId { get; set; }

    public string? Reason { get; set; }

    public virtual User? ChangedByUser { get; set; }

    public virtual Order Order { get; set; } = null!;

    public virtual OrderStatus OrderStatus { get; set; } = null!;
}
