using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.RoadEvents;
using RouteUa.Application.Services.RoadEvents;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Дорожні події: перегляд і модерація (диспетчер, власник, адмін платформи), ручне додавання,
// «Оновити зараз» (прочитати Telegram-канали) і «Тестовий пост».
[ApiController]
[Route("api/road-events")]
[Authorize(Roles = RoleCodes.OfficeOrAdmin)]
public class RoadEventsController(RoadEventService eventService, TelegramIngestService ingestService, TelegramChannelService channelService)
    : ControllerBase
{
    [HttpGet]
    public Task<List<RoadEventDto>> GetEvents([FromQuery] string? status, CancellationToken cancellationToken) =>
        eventService.GetEvents(string.IsNullOrWhiteSpace(status) ? null : status, cancellationToken);

    [HttpGet("new-count")]
    public Task<int> CountNew(CancellationToken cancellationToken) => eventService.CountNew(cancellationToken);

    [HttpGet("lookups")]
    public Task<RoadEventLookupsDto> GetLookups(CancellationToken cancellationToken) => eventService.GetLookups(cancellationToken);

    [HttpPost]
    public Task<Result<RoadEventDto>> Create(RoadEventCreateDto dto, CancellationToken cancellationToken) => eventService.Create(dto, cancellationToken);

    [HttpPost("{id:int}/confirm")]
    public Task<Result<RoadEventDto>> Confirm(int id, CancellationToken cancellationToken) => eventService.Confirm(id, cancellationToken);

    [HttpPost("{id:int}/reject")]
    public Task<Result<RoadEventDto>> Reject(int id, CancellationToken cancellationToken) => eventService.Reject(id, cancellationToken);

    [HttpPost("{id:int}/finish")]
    public Task<Result<RoadEventDto>> Finish(int id, CancellationToken cancellationToken) => eventService.Finish(id, cancellationToken);

    // «Оновити зараз»: прочитати всі активні канали, не чекаючи фонового запуску (за специфікацією — адмін і диспетчер).
    [HttpPost("telegram/poll")]
    [Authorize(Roles = RoleCodes.PlatformAdmin + "," + RoleCodes.Dispatcher)]
    public Task<Result<TelegramPollResultDto>> Poll(CancellationToken cancellationToken) => ingestService.PollAll(cancellationToken);

    // Канали — щоб вибрати, «від імені» якого прогнати тестовий пост (з фільтром чи без).
    [HttpGet("telegram/channels")]
    public Task<List<TelegramChannelDto>> GetChannels(CancellationToken cancellationToken) => channelService.GetChannels(cancellationToken);

    // «Тестовий пост»: текст проходить той самий конвеєр (фільтр → ШІ → прив'язка → дублі).
    // Блок «Парсер Telegram»: що читали й що знайшли за 24 год.
    [HttpGet("telegram/stats")]
    public Task<List<TelegramChannelStatsDto>> GetStats(CancellationToken cancellationToken) => channelService.GetStats(cancellationToken);

    [HttpPost("telegram/test-post")]
    [Authorize(Roles = RoleCodes.PlatformAdmin + "," + RoleCodes.Dispatcher)]
    public async Task<Result<TestPostResultDto>> TestPost(TestPostDto dto, CancellationToken cancellationToken)
    {
        var processed = await ingestService.ProcessTestPost(dto, cancellationToken);
        if (processed.Value is not { } post) return processed.Refusal!;
        return new TestPostResultDto(post, post.RoadEventId is { } id ? await eventService.GetEvent(id, cancellationToken) : null);
    }
}

// Telegram-канали — лише адмін платформи.
[ApiController]
[Route("api/admin/telegram-channels")]
[Authorize(Roles = RoleCodes.PlatformAdmin)]
public class TelegramChannelsController(TelegramChannelService channelService) : ControllerBase
{
    [HttpGet]
    public Task<List<TelegramChannelDto>> GetChannels(CancellationToken cancellationToken) => channelService.GetChannels(cancellationToken);

    [HttpPost]
    public Task<Result<TelegramChannelDto>> Create(TelegramChannelSaveDto dto, CancellationToken cancellationToken) => channelService.Create(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<Result<TelegramChannelDto>> Update(int id, TelegramChannelSaveDto dto, CancellationToken cancellationToken) =>
        channelService.Update(id, dto, cancellationToken);

    [HttpGet("{id:int}/posts")]
    public Task<List<TelegramPostDto>> GetPosts(int id, CancellationToken cancellationToken) => channelService.GetPosts(id, cancellationToken);
}
