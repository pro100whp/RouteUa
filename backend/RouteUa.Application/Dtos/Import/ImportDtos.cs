namespace RouteUa.Application.Dtos.Import;

public record ImportTable(List<string> Headers, List<ImportRawRow> Rows);

public record ImportRawRow(int RowNumber, Dictionary<string, string> Values);

public class OrderImportRowDto
{
    public int RowNumber { get; set; }
    public DateOnly? DeliveryDate { get; set; }
    public string Phone { get; set; } = "";
    public string? CustomerName { get; set; }
    public string Street { get; set; } = "";
    public string House { get; set; } = "";
    public string? Entrance { get; set; }
    public int Floor { get; set; } = 1;
    public string? Apartment { get; set; }
    public TimeOnly? WindowFrom { get; set; }
    public TimeOnly? WindowTo { get; set; }
    public string? Comment { get; set; }
    public List<OrderImportItemDto> Items { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
}

public record OrderImportItemDto(int ProductId, string ProductName, int Quantity);

public record OrderImportPreviewDto(List<OrderImportRowDto> Rows, List<string> FileErrors, int ValidCount, int ErrorCount);

public class OrderImportCommitDto
{
    public List<OrderImportRowDto> Rows { get; set; } = [];
}

public record OrderImportResultDto(
    int CreatedOrders, int CreatedCustomers, int CreatedAddresses, List<OrderImportFailureDto> Failed);

public record OrderImportFailureDto(int RowNumber, string Error);
