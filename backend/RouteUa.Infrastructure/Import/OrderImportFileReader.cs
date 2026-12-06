using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using RouteUa.Application.Dtos.Import;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Import;

// Читає файл імпорту замовлень: xlsx (ClosedXML) або csv (роздільник ; , або табуляція).
// Результат — проста таблиця: перший непорожній рядок — заголовки, далі — рядки з текстом клітинок.
public class OrderImportFileReader : IOrderImportFileReader
{
    public ImportTable Read(Stream file, string fileName)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        try
        {
            return extension switch
            {
                ".xlsx" => ReadExcel(file),
                ".csv" => CsvReader.Read(file),
                _ => throw new BadRequestException("Підтримуються лише файли .xlsx і .csv."),
            };
        }
        catch (AppException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new BadRequestException("Не вдалося прочитати файл. Перевірте, що це справжній .xlsx або .csv (можна взяти наш шаблон).");
        }
    }

    private static ImportTable ReadExcel(Stream file)
    {
        using var workbook = new XLWorkbook(file);
        // Беремо аркуш «Замовлення» з шаблону, а якщо його немає — перший аркуш.
        var sheet = workbook.Worksheets.FirstOrDefault(w => w.Name == OrderImportTemplateBuilder.OrdersSheetName)
                    ?? workbook.Worksheet(1);
        var usedRange = sheet.RangeUsed();
        if (usedRange == null) return new ImportTable([], []);

        var rows = usedRange.RowsUsed().ToList();
        var headers = rows[0].Cells(1, usedRange.ColumnCount()).Select(c => CellText(c)).ToList();

        var result = new List<ImportRawRow>();
        foreach (var row in rows.Skip(1))
        {
            var values = new Dictionary<string, string>();
            for (var column = 0; column < headers.Count; column++)
            {
                values.TryAdd(headers[column], CellText(row.Cell(column + 1)));
            }
            if (values.Values.Any(v => v != "")) result.Add(new ImportRawRow(row.RowNumber(), values));
        }
        return new ImportTable(headers, result);
    }

    // Текст клітинки. Дати й час Excel зберігає числами — перетворюємо в «2026-12-07» і «09:30».
    private static string CellText(IXLCell cell)
    {
        var value = cell.Value;
        switch (value.Type)
        {
            case XLDataType.DateTime:
                var dateTime = value.GetDateTime();
                return dateTime.Date <= new DateTime(1900, 1, 1)
                    ? dateTime.ToString("HH:mm", CultureInfo.InvariantCulture)
                    : dateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            case XLDataType.TimeSpan:
                return value.GetTimeSpan().ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            case XLDataType.Number:
                return value.GetNumber().ToString(CultureInfo.InvariantCulture);
            case XLDataType.Blank:
                return "";
            default:
                return cell.GetFormattedString().Trim();
        }
    }
}

// Простий розбір CSV: лапки "..." з подвоєними "" всередині, роздільник визначаємо за заголовком.
public static class CsvReader
{
    public static ImportTable Read(Stream file)
    {
        var lines = SplitLines(DecodeText(file));
        if (lines.Count == 0) return new ImportTable([], []);

        var separator = DetectSeparator(lines[0]);
        var headers = ParseLine(lines[0], separator);
        var rows = new List<ImportRawRow>();
        for (var i = 1; i < lines.Count; i++)
        {
            var cells = ParseLine(lines[i], separator);
            if (cells.All(c => c.Trim() == "")) continue;
            var values = new Dictionary<string, string>();
            for (var column = 0; column < headers.Count; column++)
            {
                values.TryAdd(headers[column], column < cells.Count ? cells[column].Trim() : "");
            }
            rows.Add(new ImportRawRow(i + 1, values)); // номер рядка як у Excel (з 1, заголовок — рядок 1)
        }
        return new ImportTable(headers, rows);
    }

    // UTF-8 (з BOM або без); якщо файл не є коректним UTF-8 — це, найімовірніше, Windows-1251 з Excel.
    private static string DecodeText(Stream file)
    {
        using var memory = new MemoryStream();
        file.CopyTo(memory);
        var bytes = memory.ToArray();
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1251).GetString(bytes);
        }
    }

    private static List<string> SplitLines(string text) =>
        text.Replace("\r\n", "\n").Split('\n').Where(line => line.Trim() != "").ToList();

    private static char DetectSeparator(string headerLine)
    {
        char[] candidates = [';', ',', '\t'];
        return candidates.OrderByDescending(c => headerLine.Count(ch => ch == c)).First();
    }

    private static List<string> ParseLine(string line, char separator)
    {
        var cells = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '"' && inQuotes && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
            else if (ch == '"') inQuotes = !inQuotes;
            else if (ch == separator && !inQuotes) { cells.Add(current.ToString()); current.Clear(); }
            else current.Append(ch);
        }
        cells.Add(current.ToString());
        return cells;
    }
}
