namespace RouteUa.Application.Reports;

public record ReportDocument(
    string BusinessName,
    string Title,
    string Period,
    DateTime GeneratedAtKyiv,
    List<ReportSection> Sections);

public record ReportSection(
    string? Title,
    List<string> Columns,
    List<object?[]> Rows,
    object?[]? Total = null,
    List<string>? Notes = null);
