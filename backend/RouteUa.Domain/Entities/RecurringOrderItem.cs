using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RecurringOrderItem
{
    public int Id { get; set; }

    public int RecurringOrderId { get; set; }

    public int ProductId { get; set; }

    public int Quantity { get; set; }

    public virtual Product Product { get; set; } = null!;

    public virtual RecurringOrder RecurringOrder { get; set; } = null!;
}
