using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Customers;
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

    public async Task<CustomerDto> CreateCustomer(CustomerSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = new Customer { BusinessId = _currentUser.GetBusinessId() };
        ApplyFields(customer, dto);
        _db.Customers.Add(customer);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<CustomerDto> UpdateCustomer(int id, CustomerSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(id, cancellationToken);
        ApplyFields(customer, dto);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    // Видалити можна лише клієнта без замовлень (замовлення — історія, їх не видаляємо).
    public async Task DeleteCustomer(int id, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(id, cancellationToken);
        if (await _db.Orders.AnyAsync(o => o.CustomerAddress.CustomerId == id, cancellationToken))
            throw new ConflictException("У клієнта є замовлення — видалити його не можна.");

        _db.CustomerAddresses.RemoveRange(customer.CustomerAddresses);
        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CustomerDto> AddAddress(int customerId, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = new CustomerAddress { Customer = customer };
        await ApplyAddressFields(customerAddress, dto, cancellationToken);
        customer.CustomerAddresses.Add(customerAddress);
        KeepSingleDefault(customer, customerAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<CustomerDto> UpdateAddress(int customerId, int customerAddressId, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = customer.CustomerAddresses.FirstOrDefault(ca => ca.Id == customerAddressId)
                              ?? throw new NotFoundException("Адресу клієнта не знайдено.");
        await ApplyAddressFields(customerAddress, dto, cancellationToken);
        KeepSingleDefault(customer, customerAddress);
        await _db.SaveChangesAsync(cancellationToken);
        return customer.ToDto();
    }

    public async Task<CustomerDto> DeleteAddress(int customerId, int customerAddressId, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        var customerAddress = customer.CustomerAddresses.FirstOrDefault(ca => ca.Id == customerAddressId)
                              ?? throw new NotFoundException("Адресу клієнта не знайдено.");
        if (await _db.Orders.AnyAsync(o => o.CustomerAddressId == customerAddressId, cancellationToken))
            throw new ConflictException("На цю адресу вже є замовлення — видалити її не можна.");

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

    private static void ApplyFields(Customer customer, CustomerSaveDto dto)
    {
        customer.FullName = dto.FullName.Trim();
        customer.Phone = PhoneNormalizer.Normalize(dto.Phone)
                         ?? throw new BadRequestException("Телефон клієнта має бути у форматі +380XXXXXXXXX (або 0XXXXXXXXX).");
        customer.Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
    }

    private async Task ApplyAddressFields(CustomerAddress customerAddress, CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        customerAddress.Address = await ResolveBuilding(dto, cancellationToken);
        customerAddress.Label = EmptyToNull(dto.Label);
        customerAddress.Entrance = EmptyToNull(dto.Entrance);
        customerAddress.Floor = dto.Floor;
        customerAddress.Apartment = EmptyToNull(dto.Apartment);
        customerAddress.IsDefault = dto.IsDefault;

        if (customerAddress.Address.Floors.HasValue && dto.Floor > customerAddress.Address.Floors)
            throw new BadRequestException($"У будинку лише {customerAddress.Address.Floors} поверхів, а вказано {dto.Floor}.");
    }

    // Будинок: вибраний зі списку (AddressId) або введений текстом (знайдемо в БД чи через геокодер).
    private async Task<Address> ResolveBuilding(CustomerAddressSaveDto dto, CancellationToken cancellationToken)
    {
        if (dto.AddressId.HasValue)
        {
            return await _db.Addresses.FirstOrDefaultAsync(a => a.Id == dto.AddressId, cancellationToken)
                   ?? throw new BadRequestException("Вибраний будинок не знайдено.");
        }
        if (string.IsNullOrWhiteSpace(dto.Street) || string.IsNullOrWhiteSpace(dto.House))
            throw new BadRequestException("Виберіть будинок зі списку або введіть вулицю й номер будинку.");

        var (address, _) = await _addressService.FindOrCreate(dto.Street, dto.House, cancellationToken);
        return address;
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
