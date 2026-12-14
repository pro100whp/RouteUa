using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Import;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Application.Services;
using RouteUa.Application.Services.Import;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Замовлення: список на дату з фільтрами, створення/редагування, скасування (через історію статусів), історія.
[ApiController]
[Route("api/orders")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class OrdersController(OrderService orderService) : ControllerBase
{
    // GET /api/orders?date=2026-12-07&status=New&bank=Left&search=Хрещатик
    [HttpGet]
    public Task<List<OrderListItemDto>> GetOrders([FromQuery] OrderFilterDto filter, CancellationToken cancellationToken) =>
        orderService.GetOrders(filter, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<OrderDto> GetOrder(int id, CancellationToken cancellationToken) => orderService.GetOrder(id, cancellationToken);

    [HttpPost]
    public Task<Result<OrderDto>> CreateOrder(OrderSaveDto dto, CancellationToken cancellationToken) =>
        orderService.CreateOrder(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<Result<OrderDto>> UpdateOrder(int id, OrderSaveDto dto, CancellationToken cancellationToken) =>
        orderService.UpdateOrder(id, dto, cancellationToken);

    // Скасування замість видалення: у історії з'являється статус «Скасоване».
    [HttpPost("{id:int}/cancel")]
    public Task<Result<OrderDto>> CancelOrder(int id, OrderCancelDto dto, CancellationToken cancellationToken) =>
        orderService.CancelOrder(id, dto, cancellationToken);

    [HttpGet("{id:int}/history")]
    public Task<List<OrderStatusHistoryDto>> GetHistory(int id, CancellationToken cancellationToken) =>
        orderService.GetHistory(id, cancellationToken);

    // Невдалі доставки, де вичерпано повторні спроби — «потребує уваги диспетчера».
    [HttpGet("attention")]
    public Task<List<AttentionOrderDto>> GetAttention(CancellationToken cancellationToken) =>
        orderService.GetAttention(cancellationToken);

    // Нотатка диспетчера про невдалу доставку.
    [HttpPut("{id:int}/note")]
    public async Task<IActionResult> SaveNote(int id, OrderNoteDto dto, CancellationToken cancellationToken)
    {
        await orderService.SaveNote(id, dto, cancellationToken);
        return NoContent();
    }

    // «Запланувати ще раз»: нова спроба на дату (нове замовлення з тими самими товарами).
    [HttpPost("{id:int}/retry")]
    public Task<Result<OrderDto>> Retry(int id, OrderRetryDto dto, CancellationToken cancellationToken) =>
        orderService.Retry(id, dto, cancellationToken);
}

// Імпорт замовлень з файлу: шаблон → перегляд → підтвердження.
[ApiController]
[Route("api/orders/import")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class OrderImportController(OrderImportService importService) : ControllerBase
{
    private const long MaxFileBytes = 5 * 1024 * 1024;
    private const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    [HttpGet("template")]
    public async Task<IActionResult> GetTemplate(CancellationToken cancellationToken)
    {
        var bytes = await importService.BuildTemplate(cancellationToken);
        return File(bytes, XlsxContentType, "routeua-orders-template.xlsx");
    }

    // multipart/form-data з полем "file" (.xlsx або .csv). Нічого не зберігає — лише перевіряє.
    [HttpPost("preview")]
    [RequestSizeLimit(MaxFileBytes)]
    public async Task<Result<OrderImportPreviewDto>> Preview(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
            return Refusal.BadRequest("Виберіть файл для імпорту.");

        await using var stream = file.OpenReadStream();
        return await importService.Preview(stream, file.FileName, cancellationToken);
    }

    [HttpPost("commit")]
    public Task<OrderImportResultDto> Commit(OrderImportCommitDto dto, CancellationToken cancellationToken) =>
        importService.Commit(dto, cancellationToken);
}
