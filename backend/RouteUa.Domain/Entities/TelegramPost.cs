using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class TelegramPost
{
    public int Id { get; set; }

    public int TelegramChannelId { get; set; }

    public long MessageId { get; set; }

    public string Text { get; set; } = null!;

    public DateTime PostedAt { get; set; }

    public string Url { get; set; } = null!;

    public string Status { get; set; } = null!;

    public string? StatusNote { get; set; }

    public DateTime? ProcessedAt { get; set; }

    public virtual ICollection<RoadEvent> RoadEvents { get; set; } = new List<RoadEvent>();

    public virtual TelegramChannel TelegramChannel { get; set; } = null!;
}
