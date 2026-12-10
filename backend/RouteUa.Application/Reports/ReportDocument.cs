namespace RouteUa.Application.Reports;

// Звіт для експорту (Excel / PDF): шапка (бізнес, назва, період, коли сформовано) і таблиці.
// Один формат для всіх звітів — тому один експортер Excel і один PDF на всі звіти.
public record ReportDocument(
    string BusinessName,
    string Title,
    string Period,
    DateTime GeneratedAtKyiv,
    List<ReportSection> Sections);

// Таблиця звіту. Комірки — рядок або число (int / decimal): Excel запише число як число.
// Total — рядок «Разом» (жирний), Notes — пояснення під таблицею.
public record ReportSection(
    string? Title,
    List<string> Columns,
    List<object?[]> Rows,
    object?[]? Total = null,
    List<string>? Notes = null);
