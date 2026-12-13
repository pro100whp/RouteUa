using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class Customer
{
    public int Id { get; set; }

    public int BusinessId { get; set; }

    public string FullName { get; set; } = null!;

    public string Phone { get; set; } = null!;

    public string? Note { get; set; }

    public long? TelegramChatId { get; set; }

    public string? TelegramLinkCode { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual Business Business { get; set; } = null!;

    public virtual ICollection<CustomerAddress> CustomerAddresses { get; set; } = new List<CustomerAddress>();
}
