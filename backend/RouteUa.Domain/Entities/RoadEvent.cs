using System;
using System.Collections.Generic;

namespace RouteUa.Domain.Entities;

public partial class RoadEvent
{
    public int Id { get; set; }

    public int RoadEventTypeId { get; set; }

    public int? KeyLocationId { get; set; }

    public decimal? Latitude { get; set; }

    public decimal? Longitude { get; set; }

    public string LocationText { get; set; } = null!;

    public string? Direction { get; set; }

    public string Severity { get; set; } = null!;

    public DateTime StartsAt { get; set; }

    public DateTime? EndsAt { get; set; }

    public string Status { get; set; } = null!;

    public int? TelegramPostId { get; set; }

    public decimal? AiConfidence { get; set; }

    public bool AutoConfirmed { get; set; }

    public string? Advice { get; set; }

    public int? ModeratedByUserId { get; set; }

    public DateTime CreatedAt { get; set; }

    public virtual KeyLocation? KeyLocation { get; set; }

    public virtual User? ModeratedByUser { get; set; }

    public virtual RoadEventType RoadEventType { get; set; } = null!;

    public virtual TelegramPost? TelegramPost { get; set; }
}
