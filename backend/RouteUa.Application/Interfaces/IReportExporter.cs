using RouteUa.Application.Reports;

namespace RouteUa.Application.Interfaces;

public interface IReportExporter
{
    byte[] ToExcel(ReportDocument document);
    byte[] ToPdf(ReportDocument document);
}

public interface IRouteSheetPdf
{
    byte[] Build(RouteSheet sheet);
}
