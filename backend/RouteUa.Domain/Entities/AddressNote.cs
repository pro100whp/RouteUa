using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class AddressNote
{
    public int Id { get; set; }

    public int AddressId { get; set; }

    public int BusinessId { get; set; }

    public int? CourierId { get; set; }

    public string Text { get; set; } = null!;

    public DateTime CreatedAt { get; set; }

    public virtual Address Address { get; set; } = null!;

    public virtual Business Business { get; set; } = null!;

    public virtual Courier? Courier { get; set; }
}
