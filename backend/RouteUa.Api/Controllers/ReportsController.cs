using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Services.Reports;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Звіти за період (диспетчер і власник) і їх експорт у Excel / PDF. «Виплачено» позначає лише власник.
// Фільтр у рядку запиту: ?from=2026-12-01&to=2026-12-07&courierId=1&status=Delivered
[ApiController]
[Route("api/reports")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class ReportsController(ReportService reports, ReportExportService export) : ControllerBase
{
    [HttpGet("deliveries")]
    public Task<DeliveriesReportDto> Deliveries([FromQuery] ReportFilterDto filter, CancellationToken cancellationToken) =>
        reports.GetDeliveries(filter, cancellationToken);

    [HttpGet("couriers")]
    public Task<CouriersReportDto> Couriers([FromQuery] ReportFilterDto filter, CancellationToken cancellationToken) =>
        reports.GetCouriers(filter, cancellationToken);

    [HttpGet("savings")]
    public Task<SavingsReportDto> Savings([FromQuery] ReportFilterDto filter, CancellationToken cancellationToken) =>
        reports.GetSavings(filter, cancellationToken);

    [HttpGet("impact")]
    public Task<ImpactReportDto> Impact([FromQuery] ReportFilterDto filter, CancellationToken cancellationToken) =>
        reports.GetImpact(filter, cancellationToken);

    [HttpGet("payouts")]
    public Task<PayoutsReportDto> Payouts([FromQuery] ReportFilterDto filter, CancellationToken cancellationToken) =>
        reports.GetPayouts(filter, cancellationToken);

    [HttpPut("payouts/{id:int}/paid")]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<PayoutRowDto> SetPaid(int id, PayoutPaidDto dto, CancellationToken cancellationToken) =>
        reports.SetPaid(id, dto.IsPaid, cancellationToken);

    // «Виплатити все»: кілька нарахувань одразу.
    [HttpPut("payouts/paid")]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<PayoutsPaidDto> PayAll(PayoutsPayDto dto, CancellationToken cancellationToken) =>
        reports.PayAll(dto, cancellationToken);

    // Експорт: kind — deliveries | couriers | savings | impact | payouts; format — xlsx | pdf.
    [HttpGet("{kind}/export")]
    public async Task<IActionResult> Export(string kind, [FromQuery, RegularExpression("xlsx|pdf", ErrorMessage = "Формат експорту — xlsx або pdf.")] string format, [FromQuery] ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var file = await export.Export(kind, format, filter, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }
}
