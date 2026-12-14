using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Import;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Import;

// Масовий імпорт замовлень з файлу (xlsx/csv) у 3 кроки:
// 1) GET шаблон; 2) POST preview — розбір файлу і перевірка кожного рядка (нічого не зберігає);
// 3) POST commit — збереження рядків без помилок (клієнти й будинки створюються за потреби).
public class OrderImportService
{
    private const int MaxRows = 1000;

    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly IOrderImportFileReader _fileReader;
    private readonly IOrderImportTemplateBuilder _templateBuilder;
    private readonly AddressService _addressService;
    private readonly OrderService _orderService;

    public OrderImportService(IAppDbContext db, ICurrentUser currentUser, IOrderImportFileReader fileReader,
        IOrderImportTemplateBuilder templateBuilder, AddressService addressService, OrderService orderService)
    {
        _db = db;
        _currentUser = currentUser;
        _fileReader = fileReader;
        _templateBuilder = templateBuilder;
        _addressService = addressService;
        _orderService = orderService;
    }

    public async Task<byte[]> BuildTemplate(CancellationToken cancellationToken)
    {
        var products = await LoadProducts(cancellationToken);
        var activeNames = products.Where(p => p.IsActive).Select(p => p.Name).ToList();
        return _templateBuilder.Build(OrderImportColumns.All, activeNames);
    }

    public async Task<Result<OrderImportPreviewDto>> Preview(Stream file, string fileName, CancellationToken cancellationToken)
    {
        var read = _fileReader.Read(file, fileName);
        if (read.Value is not { } table) return read.Refusal!;
        var products = await LoadProducts(cancellationToken);
        var fileErrors = CheckHeaders(table.Headers, products);
        if (table.Rows.Count > MaxRows) fileErrors.Add($"У файлі {table.Rows.Count} рядків — за раз можна імпортувати до {MaxRows}.");
        if (table.Rows.Count == 0) fileErrors.Add("У файлі немає рядків із замовленнями.");
        if (fileErrors.Count > 0) return new OrderImportPreviewDto([], fileErrors, 0, 0);

        var rows = table.Rows.Select(raw => OrderImportRowParser.Parse(NormalizeKeys(raw), products)).ToList();
        foreach (var row in rows.Where(r => r.Errors.Count == 0))
        {
            await AddDatabaseWarnings(row, cancellationToken);
        }
        MarkDuplicates(rows);

        var errorCount = rows.Count(r => r.Errors.Count > 0);
        return new OrderImportPreviewDto(rows, [], rows.Count - errorCount, errorCount);
    }

    // Зберігає кожен рядок окремо: помилка одного рядка (наприклад, адреса не знайшлась на карті) не зупиняє інші.
    public async Task<OrderImportResultDto> Commit(OrderImportCommitDto dto, CancellationToken cancellationToken)
    {
        var products = await LoadProducts(cancellationToken);
        var failed = new List<OrderImportFailureDto>();
        int createdOrders = 0, createdCustomers = 0, createdAddresses = 0;

        foreach (var row in dto.Rows.Take(MaxRows))
        {
            var errors = OrderImportRowParser.Validate(row, products);
            if (errors.Count > 0)
            {
                failed.Add(new OrderImportFailureDto(row.RowNumber, string.Join(" ", errors)));
                continue;
            }
            var saved = await SaveRow(row, cancellationToken);
            if (saved.Refusal is { } refusal)
            {
                _db.DiscardChanges(); // незбережені зміни цього рядка не повинні потрапити в наступний
                failed.Add(new OrderImportFailureDto(row.RowNumber, refusal.Message));
                continue;
            }
            createdOrders++;
            if (saved.Value.NewCustomer) createdCustomers++;
            if (saved.Value.NewAddress) createdAddresses++;
        }
        return new OrderImportResultDto(createdOrders, createdCustomers, createdAddresses, failed);
    }

    // Один рядок → (клієнт) → (будинок) → адреса клієнта → замовлення з позиціями й статусом «Нове».
    private async Task<Result<(bool NewCustomer, bool NewAddress)>> SaveRow(OrderImportRowDto row, CancellationToken cancellationToken)
    {
        // Спершу будинок: геокодування може не вдатися — тоді ще нічого не додано в контекст.
        var building = await _addressService.FindOrCreate(row.Street, row.House, cancellationToken);
        if (building.Refusal != null) return building.Refusal;
        var found = await FindOrCreateCustomer(row, cancellationToken);
        if (found.Refusal != null) return found.Refusal;
        var (address, newAddress) = building.Value;
        var (customer, newCustomer) = found.Value;
        var customerAddress = FindOrCreateCustomerAddress(customer, address, row);

        var lines = row.Items.Select(i => (i.ProductId, i.Quantity)).ToList();
        var order = await _orderService.AddOrder(customerAddress, row.DeliveryDate!.Value, row.WindowFrom, row.WindowTo, row.Comment, lines, "Import", cancellationToken);
        if (order.Refusal != null) return order.Refusal;
        await _db.SaveChangesAsync(cancellationToken);
        return (newCustomer, newAddress);
    }

    private async Task<Result<(Customer Customer, bool Created)>> FindOrCreateCustomer(OrderImportRowDto row, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var phone = PhoneNormalizer.Normalize(row.Phone)!;
        var existing = await _db.Customers.Include(c => c.CustomerAddresses)
            .FirstOrDefaultAsync(c => c.BusinessId == businessId && c.Phone == phone, cancellationToken);
        if (existing != null) return (existing, false);

        if (string.IsNullOrWhiteSpace(row.CustomerName))
            return Refusal.BadRequest("Новий клієнт: вкажіть ім'я в колонці «Клієнт».");
        var customer = new Customer { BusinessId = businessId, FullName = row.CustomerName.Trim(), Phone = phone };
        _db.Customers.Add(customer);
        return (customer, true);
    }

    // Адреса клієнта = той самий будинок і та сама квартира; інакше — нова адреса клієнта.
    private CustomerAddress FindOrCreateCustomerAddress(Customer customer, Address address, OrderImportRowDto row)
    {
        // Будинок збігається: за Id (будинок уже в БД) або це той самий новий об'єкт, ще не збережений (Id = 0).
        var existing = customer.CustomerAddresses.FirstOrDefault(ca =>
            ((address.Id != 0 && ca.AddressId == address.Id) || ca.Address == address) && ca.Apartment == row.Apartment);
        if (existing != null) return existing;

        var customerAddress = new CustomerAddress
        {
            Customer = customer,
            Address = address,
            Entrance = row.Entrance,
            Floor = row.Floor,
            Apartment = row.Apartment,
            IsDefault = customer.CustomerAddresses.Count == 0,
        };
        customer.CustomerAddresses.Add(customerAddress);
        _db.CustomerAddresses.Add(customerAddress);
        return customerAddress;
    }

    // Попередження для перегляду: новий клієнт / новий будинок (буде геокодовано під час імпорту).
    private async Task AddDatabaseWarnings(OrderImportRowDto row, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var phone = PhoneNormalizer.Normalize(row.Phone);
        var customerName = await _db.Customers.Where(c => c.BusinessId == businessId && c.Phone == phone)
            .Select(c => c.FullName).FirstOrDefaultAsync(cancellationToken);
        if (customerName == null && string.IsNullOrWhiteSpace(row.CustomerName))
            row.Errors.Add("Клієнта з таким телефоном немає — вкажіть ім'я в колонці «Клієнт», щоб створити нового.");
        else if (customerName == null)
            row.Warnings.Add("Новий клієнт буде створений.");

        var street = AddressNormalizer.NormalizeStreet(row.Street);
        var house = AddressNormalizer.NormalizeHouse(row.House);
        if (!await _db.Addresses.AnyAsync(a => a.Street == street && a.House == house, cancellationToken))
            row.Warnings.Add("Нового будинку немає в довіднику — координати буде знайдено на карті під час імпорту.");
    }

    // Однакові рядки (той самий телефон, дата й адреса) — найімовірніше дубль у файлі.
    private static void MarkDuplicates(List<OrderImportRowDto> rows)
    {
        var groups = rows.Where(r => r.Errors.Count == 0)
            .GroupBy(r => (PhoneNormalizer.Normalize(r.Phone), r.DeliveryDate,
                AddressNormalizer.NormalizeStreet(r.Street), AddressNormalizer.NormalizeHouse(r.House), r.Apartment))
            .Where(g => g.Count() > 1);
        foreach (var group in groups)
        {
            var numbers = string.Join(", ", group.Select(r => r.RowNumber));
            foreach (var row in group) row.Warnings.Add($"Схоже на дубль: рядки {numbers}.");
        }
    }

    private static List<string> CheckHeaders(List<string> headers, IReadOnlyList<ImportProduct> products)
    {
        var known = OrderImportColumns.All.Concat(products.Select(p => p.Name)).Select(OrderImportColumns.NormalizeHeader).ToHashSet();
        var present = headers.Select(OrderImportColumns.NormalizeHeader).ToHashSet();
        var errors = OrderImportColumns.Required
            .Where(column => !present.Contains(OrderImportColumns.NormalizeHeader(column)))
            .Select(column => $"У файлі немає обов'язкової колонки «{column}». Завантажте шаблон і заповніть його.")
            .ToList();
        errors.AddRange(headers.Where(h => h.Trim() != "" && !known.Contains(OrderImportColumns.NormalizeHeader(h)))
            .Select(h => $"Невідома колонка «{h}» — якщо це товар, перевірте назву в довіднику товарів."));
        return errors;
    }

    private static ImportRawRow NormalizeKeys(ImportRawRow raw)
    {
        var values = new Dictionary<string, string>();
        foreach (var (header, value) in raw.Values)
        {
            values.TryAdd(OrderImportColumns.NormalizeHeader(header), value);
        }
        return raw with { Values = values };
    }

    private async Task<List<ImportProduct>> LoadProducts(CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        return await _db.Products.Where(p => p.BusinessId == businessId)
            .Select(p => new ImportProduct(p.Id, p.Name, p.IsActive))
            .ToListAsync(cancellationToken);
    }
}
