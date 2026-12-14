using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.RoadEvents;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Constants;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services.RoadEvents;

// Telegram-канали (сторінка адміна платформи): список, додати, вимкнути, увімкнути фільтр ключових слів.
public partial class TelegramChannelService(IAppDbContext db)
{
    private const int RecentPostsLimit = 50;

    public async Task<List<TelegramChannelDto>> GetChannels(CancellationToken cancellationToken) =>
        (await db.TelegramChannels.OrderBy(c => c.Id)
            .Select(c => new TelegramChannelDto(c.Id, c.Username, c.Title, c.IsActive, c.UseKeywordFilter, c.LastMessageId,
                c.LastCheckedAt, c.LastError, c.TelegramPosts.Count, c.TelegramPosts.SelectMany(p => p.RoadEvents).Count()))
            .ToListAsync(cancellationToken))
        // час у БД — UTC: позначаємо, щоб у JSON був суфікс «Z»
        .Select(c => c with { LastCheckedAt = c.LastCheckedAt is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null })
        .ToList();

    // Статистика активних каналів за останні 24 год (за часом публікації поста; тестові пости не рахуємо).
    public async Task<List<TelegramChannelStatsDto>> GetStats(CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddHours(-24);
        var channels = await db.TelegramChannels.Where(c => c.IsActive).OrderBy(c => c.Id).ToListAsync(cancellationToken);
        var posts = (await db.TelegramPosts.Where(p => p.MessageId > 0 && p.PostedAt >= since)
                .Select(p => new { p.TelegramChannelId, p.Status, HasEvent = p.RoadEvents.Any() })
                .ToListAsync(cancellationToken))
            .ToLookup(p => p.TelegramChannelId);

        return channels.Select(c => new TelegramChannelStatsDto(c.Id, c.Username, c.Title,
            c.LastCheckedAt is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null, c.LastError,
            posts[c.Id].Count(),
            posts[c.Id].Count(p => p.Status == TelegramPostStatuses.Skipped),
            posts[c.Id].Count(p => p.Status == TelegramPostStatuses.Irrelevant),
            posts[c.Id].Count(p => p.HasEvent),
            posts[c.Id].Count(p => p.Status == TelegramPostStatuses.Relevant && !p.HasEvent),
            posts[c.Id].Count(p => p.Status == TelegramPostStatuses.Failed))).ToList();
    }

    public async Task<Result<TelegramChannelDto>> Create(TelegramChannelSaveDto dto, CancellationToken cancellationToken)
    {
        if (NormalizeUsername(dto.Username) is not { } username)
            return Refusal.BadRequest("Username каналу — 5–32 латинські літери, цифри або «_» (наприклад, kyivpasstrans).");
        if (await db.TelegramChannels.AnyAsync(c => c.Username == username, cancellationToken))
            return Refusal.Conflict($"Канал @{username} уже є в списку.");

        var channel = new TelegramChannel
        {
            Username = username,
            Title = string.IsNullOrWhiteSpace(dto.Title) ? null : dto.Title.Trim(),
            IsActive = true,   // новий канал одразу читаємо (вимкнути можна в списку)
            UseKeywordFilter = dto.UseKeywordFilter,
        };
        db.TelegramChannels.Add(channel);
        await db.SaveChangesAsync(cancellationToken);
        return await GetChannel(channel.Id, cancellationToken);
    }

    // Змінити можна назву, «активний» і фільтр; username — ні (до нього прив'язані прочитані пости).
    public async Task<Result<TelegramChannelDto>> Update(int id, TelegramChannelSaveDto dto, CancellationToken cancellationToken)
    {
        var channel = await db.TelegramChannels.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                      ?? throw new NotFoundException("Канал не знайдено.");
        if (NormalizeUsername(dto.Username) != channel.Username)
            return Refusal.BadRequest("Username каналу змінити не можна — додайте новий канал, а цей вимкніть.");

        channel.Title = string.IsNullOrWhiteSpace(dto.Title) ? null : dto.Title.Trim();
        channel.IsActive = dto.IsActive;
        channel.UseKeywordFilter = dto.UseKeywordFilter;
        await db.SaveChangesAsync(cancellationToken);
        return await GetChannel(id, cancellationToken);
    }

    public async Task<List<TelegramPostDto>> GetPosts(int channelId, CancellationToken cancellationToken)
    {
        if (!await db.TelegramChannels.AnyAsync(c => c.Id == channelId, cancellationToken))
            throw new NotFoundException("Канал не знайдено.");
        var posts = await db.TelegramPosts.Where(p => p.TelegramChannelId == channelId)
            .OrderByDescending(p => p.Id).Take(RecentPostsLimit)
            .Select(p => new { Post = p, EventId = p.RoadEvents.Select(e => (int?)e.Id).FirstOrDefault() })
            .ToListAsync(cancellationToken);
        return posts.Select(x => new TelegramPostDto(x.Post.Id, x.Post.MessageId, x.Post.Text,
            DateTime.SpecifyKind(x.Post.PostedAt, DateTimeKind.Utc), x.Post.Url, x.Post.Status, x.Post.StatusNote, x.EventId)).ToList();
    }

    private async Task<TelegramChannelDto> GetChannel(int id, CancellationToken cancellationToken) =>
        (await GetChannels(cancellationToken)).First(c => c.Id == id);

    // «@kievreal1», «https://t.me/kievreal1», «t.me/s/kievreal1» → «kievreal1»; неправильний username → null.
    public static string? NormalizeUsername(string input)
    {
        var text = input.Trim();
        var link = TelegramLink().Match(text);
        if (link.Success) text = link.Groups[1].Value;
        text = text.TrimStart('@').Trim('/');
        return UsernameFormat().IsMatch(text) ? text : null;
    }

    [GeneratedRegex(@"t\.me/(?:s/)?([^/?#\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex TelegramLink();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{4,31}$")]
    private static partial Regex UsernameFormat();
}
