using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Product
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public string Name { get; set; } = null!;

    public decimal UnitWeightKg { get; set; }

    public decimal Price { get; set; }

    public bool IsActive { get; set; }

    public virtual Business Business { get; set; } = null!;

    public virtual ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}
