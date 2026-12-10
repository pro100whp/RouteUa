using RouteUa.Application.Reports;

namespace RouteUa.Application.Interfaces;

// Експорт звіту у файл. Реалізація — Infrastructure (ClosedXML для Excel, QuestPDF для PDF).
public interface IReportExporter
{
    byte[] ToExcel(ReportDocument document);
    byte[] ToPdf(ReportDocument document);
}

// PDF маршрутного листа кур'єра (QuestPDF + QR-коди маршруту в Google Maps).
public interface IRouteSheetPdf
{
    byte[] Build(RouteSheet sheet);
}
