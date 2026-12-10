using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Reports;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Reports;

namespace RouteUa.Application.Services.Reports;

// Готовий файл звіту для завантаження.
public record ReportFile(byte[] Content, string ContentType, string FileName);

// Експорт будь-якого звіту в Excel або PDF: ті самі дані, що на сторінці, + шапка з бізнесом і періодом.
public class ReportExportService(IAppDbContext db, ICurrentUser currentUser, ReportService reports, IReportExporter exporter)
{
    public const string XlsxContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    public const string PdfContentType = "application/pdf";

    // Звіти: код у адресі → назва.
    public static readonly Dictionary<string, string> Titles = new()
    {
        ["deliveries"] = "Доставки",
        ["couriers"] = "Кур'єри",
        ["savings"] = "Економія від оптимізації",
        ["impact"] = "Вплив світла і доріг",
        ["payouts"] = "Виплати кур'єрам",
    };

    public async Task<ReportFile> Export(string kind, string format, ReportFilterDto filter, CancellationToken cancellationToken)
    {
        if (!Titles.TryGetValue(kind, out var title)) throw new NotFoundException("Такого звіту немає.");
        if (format is not ("xlsx" or "pdf")) throw new BadRequestException("Формат експорту — xlsx або pdf.");

        var sections = kind switch
        {
            "deliveries" => ReportDocuments.Deliveries(await reports.GetDeliveries(filter, cancellationToken)),
            "couriers" => ReportDocuments.Couriers(await reports.GetCouriers(filter, cancellationToken)),
            "savings" => ReportDocuments.Savings(await reports.GetSavings(filter, cancellationToken)),
            "impact" => ReportDocuments.Impact(await reports.GetImpact(filter, cancellationToken)),
            _ => ReportDocuments.Payouts(await reports.GetPayouts(filter, cancellationToken)),
        };
        var document = new ReportDocument(await BusinessName(cancellationToken), title,
            await PeriodText(filter, cancellationToken), KyivClock.FromUtc(DateTime.UtcNow), sections);

        var fileName = $"routeua-{kind}-{filter.From:yyyy-MM-dd}_{filter.To:yyyy-MM-dd}.{format}";
        return format == "xlsx"
            ? new ReportFile(exporter.ToExcel(document), XlsxContentType, fileName)
            : new ReportFile(exporter.ToPdf(document), PdfContentType, fileName);
    }

    private async Task<string> BusinessName(CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        return await db.Businesses.Where(b => b.Id == businessId).Select(b => b.Name).FirstAsync(cancellationToken);
    }

    // «01.12.2026 — 07.12.2026 · кур'єр: Олег Сидоренко · статус: Доставлено»
    private async Task<string> PeriodText(ReportFilterDto filter, CancellationToken cancellationToken)
    {
        var text = filter.From == filter.To
            ? ReportDocuments.Date(filter.From)
            : $"{ReportDocuments.Date(filter.From)} — {ReportDocuments.Date(filter.To)}";
        if (filter.CourierId is { } courierId)
            text += " · кур'єр: " + await db.Couriers.Where(c => c.Id == courierId).Select(c => c.FullName).FirstOrDefaultAsync(cancellationToken);
        if (filter.Status is { } status)
            text += " · статус: " + await db.OrderStatuses.Where(s => s.Code == status).Select(s => s.Name).FirstOrDefaultAsync(cancellationToken);
        return text;
    }
}
