using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class User
{
    public int Id { get; set; }

    public int? BusinessId { get; set; }

    public int RoleId { get; set; }

    public string Login { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    public string FullName { get; set; } = null!;

    public string? Phone { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Business? Business { get; set; }

    public virtual Courier? Courier { get; set; }

    public virtual ICollection<OrderStatusHistory> OrderStatusHistories { get; set; } = new List<OrderStatusHistory>();

    public virtual ICollection<RoadEvent> RoadEvents { get; set; } = new List<RoadEvent>();

    public virtual Role Role { get; set; } = null!;

    public virtual ICollection<RoutePlan> RoutePlans { get; set; } = new List<RoutePlan>();
}
