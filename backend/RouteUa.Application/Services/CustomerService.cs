using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Customers;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Entities;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services;

// Клієнти бізнесу та їхні адреси (таблиця CustomerAddresses: будинок + квартира/під'їзд/поверх).
// Кожен запит фільтрується за BusinessId поточного користувача — чужих клієнтів не видно.
public class CustomerService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;
    private readonly AddressService _addressService;

    public CustomerService(IAppDbContext db, ICurrentUser currentUser, AddressService addressService)
    {
        _db = db;
        _currentUser = currentUser;
        _addressService = addressService;
    }

    public async Task<List<CustomerListItemDto>> GetCustomers(string? search, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var query = _db.Customers.Include(c => c.CustomerAddresses).ThenInclude(ca => ca.Address)
            .Where(c => c.BusinessId == businessId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            query = query.Where(c => c.FullName.Contains(text) || c.Phone.Contains(text)
                                     || c.CustomerAddresses.Any(ca => ca.Address.Street.Contains(text)));
        }

        var customers = await query.OrderBy(c => c.FullName).ToListAsync(cancellationToken);
        return customers.Select(ToListItem).ToList();
    }

    public async Task<CustomerDto> GetCustomer(int id, CancellationToken cancellationToken)
    {
        return (await FindCustomer(id, cancellationToken)).ToDto();
    }

    public async Task<Result<CustomerDto>> CreateCustomer(CustomerSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = new Customer { BusinessId = _currentUser.GetBusinessId() };
        if (await ApplyFields(customer, dto, cancellationToken) is { } refusal) return refusal;
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<Result<CustomerDto>> UpdateCustomer(int id, CustomerSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(id, cancellationToken);
        if (await ApplyFields(customer, dto, cancellationToken) is { } refusal) return refusal;
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    // Видалити можна лише клієнта без замовлень (замовлення — історія, їх не видаляємо).
    public async Task<Refusal?> DeleteCustomer(int id, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(id, cancellationToken);
        if (await _db.Orders.AnyAsync(o => o.CustomerAddress.CustomerId == id, cancellationToken))
            return Refusal.Conflict("У клієнта є замовлення — видалити його не можна.");

        _db.CustomerAddresses.RemoveRange(customer.CustomerAddresses);
        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync(cancellationToken);
        return null;
    }

    public async Task<Result<CustomerDto>> AddAddress(int customerId, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = new CustomerAddress { Customer = customer };
        if (await ApplyAddressFields(customer, customerAddress, dto, cancellationToken) is { } refusal) return refusal;
        customer.CustomerAddresses.Add(customerAddress);
        KeepSingleDefault(customer, customerAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<Result<CustomerDto>> UpdateAddress(int customerId, int customerAddressId, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = customer.CustomerAddresses.FirstOrDefault(ca => ca.Id == customerAddressId)
                              ?? throw new NotFoundException("Адресу клієнта не знайдено.");
        if (await ApplyAddressFields(customer, customerAddress, dto, cancellationToken) is { } refusal) return refusal;
        KeepSingleDefault(customer, customerAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<Result<CustomerDto>> DeleteAddress(int customerId, int customerAddressId, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = customer.CustomerAddresses.FirstOrDefault(ca => ca.Id == customerAddressId)
                              ?? throw new NotFoundException("Адресу клієнта не знайдено.");
        if (await _db.Orders.AnyAsync(o => o.CustomerAddressId == customerAddressId, cancellationToken))
            return Refusal.Conflict("На цю адресу вже є замовлення — видалити її не можна.");

        customer.CustomerAddresses.Remove(customerAddress);
        _db.CustomerAddresses.Remove(customerAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    // Клієнт поточного бізнесу з адресами; чужий клієнт для користувача «не існує» (404).
    private async Task<Customer> FindCustomer(int id, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        return await _db.Customers
                   .Include(c => c.CustomerAddresses).ThenInclude(ca => ca.Address)
                   .FirstOrDefaultAsync(c => c.Id == id && c.BusinessId == businessId, cancellationToken)
               ?? throw new NotFoundException("Клієнта не знайдено.");
    }

    private async Task<Refusal?> ApplyFields(Customer customer, CustomerSaveDto dto, CancellationToken cancellationToken)
    {
        if (PhoneNormalizer.Normalize(dto.Phone) is not { } phone)
            return Refusal.BadRequest("Телефон клієнта має бути у форматі +380XXXXXXXXX (або 0XXXXXXXXX).");
        var sameName = await _db.Customers.Where(c => c.BusinessId == customer.BusinessId && c.Phone == phone && c.Id != customer.Id)
            .Select(c => c.FullName).FirstOrDefaultAsync(cancellationToken);
        if (sameName != null) return Refusal.Conflict($"Клієнт з таким телефоном уже є: {sameName}.");

        customer.FullName = dto.FullName.Trim();
        customer.Phone = phone;
        customer.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
        return null;
    }

    private async Task<Refusal?> ApplyAddressFields(Customer customer, CustomerAddress customerAddress, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        var building = await ResolveBuilding(dto, cancellationToken);
        if (building.Value is not { } address) return building.Refusal;
        if (address.Floors.HasValue && dto.Floor > address.Floors)
            return Refusal.BadRequest($"У будинку лише {address.Floors} поверхів, а вказано {dto.Floor}.");
        if (address.Id != 0 && customer.CustomerAddresses.Any(ca => ca != customerAddress && ca.AddressId == address.Id && ca.Apartment == EmptyToNull(dto.Apartment)))
            return Refusal.Conflict("Ця адреса (з такою квартирою) вже додана клієнту.");

        customerAddress.Address = address;
        customerAddress.Label = EmptyToNull(dto.Label);
        customerAddress.Entrance = EmptyToNull(dto.Entrance);
        customerAddress.Floor = dto.Floor;
        customerAddress.Apartment = EmptyToNull(dto.Apartment);
        customerAddress.IsDefault = dto.IsDefault;
        return null;
    }

    // Будинок: вибраний зі списку (AddressId) або введений текстом (знайдемо в БД чи через геокодер).
    private async Task<Result<Address>> ResolveBuilding(CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        if (dto.AddressId.HasValue)
        {
            var chosen = await _db.Addresses.FirstOrDefaultAsync(a => a.Id == dto.AddressId, cancellationToken);
            return chosen != null ? chosen : Refusal.BadRequest("Вибраний будинок не знайдено.");
        }
        if (string.IsNullOrWhiteSpace(dto.Street) || string.IsNullOrWhiteSpace(dto.House))
            return Refusal.BadRequest("Виберіть будинок зі списку або введіть вулицю й номер будинку.");

        var found = await _addressService.FindOrCreate(dto.Street, dto.House, cancellationToken);
        return found.Refusal is { } refusal ? refusal : found.Value.Address;
    }

    // Основна адреса може бути лише одна; перша адреса клієнта стає основною автоматично.
    private static void KeepSingleDefault(Customer customer, CustomerAddress changed)
    {
        if (customer.CustomerAddresses.Count == 1) changed.IsDefault = true;
        if (!changed.IsDefault) return;
        foreach (var other in customer.CustomerAddresses.Where(ca => ca != changed))
        {
            other.IsDefault = false;
        }
    }

    private static CustomerListItemDto ToListItem(Customer customer)
    {
        var main = customer.CustomerAddresses.FirstOrDefault(ca => ca.IsDefault) ?? customer.CustomerAddresses.FirstOrDefault();
        return new CustomerListItemDto(customer.Id, customer.FullName, customer.Phone, customer.Note,
            customer.CustomerAddresses.Count, main == null ? null : DtoMappings.FormatAddress(main));
    }

    private static string? EmptyToNull(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
