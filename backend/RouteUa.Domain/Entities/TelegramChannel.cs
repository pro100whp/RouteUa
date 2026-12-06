using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class TelegramChannel
{
    public int Id { get; set; }

    public string Username { get; set; } = null!;

    public string? Title { get; set; }

    public bool IsActive { get; set; }

    public long? LastMessageId { get; set; }

    public virtual ICollection<TelegramPost> TelegramPosts { get; set; } = new List<TelegramPost>();
}
