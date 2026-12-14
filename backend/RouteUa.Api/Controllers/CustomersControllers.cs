using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Customers;
using RouteUa.Application.Services;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Адреси (будинки) — спільний довідник платформи. Керують власник і диспетчер.
[ApiController]
[Route("api/addresses")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class AddressesController(AddressService addressService) : ControllerBase
{
    [HttpGet]
    public Task<List<AddressDto>> GetAddresses([FromQuery] string? search, CancellationToken cancellationToken) =>
        addressService.GetAddresses(search, cancellationToken);

    // Якщо координати не задані — їх знайде геокодер (Nominatim).
    [HttpPost]
    public Task<Result<AddressDto>> CreateAddress(AddressSaveDto dto, CancellationToken cancellationToken) =>
        addressService.CreateAddress(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<Result<AddressDto>> UpdateAddress(int id, AddressSaveDto dto, CancellationToken cancellationToken) =>
        addressService.UpdateAddress(id, dto, cancellationToken);

    [HttpDelete("{id:int}")]
    public Task<Refusal?> DeleteAddress(int id, CancellationToken cancellationToken) => addressService.DeleteAddress(id, cancellationToken);
}

// Клієнти бізнесу та їхні адреси (квартира/під'їзд/поверх у конкретному будинку).
[ApiController]
[Route("api/customers")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class CustomersController(CustomerService customerService) : ControllerBase
{
    [HttpGet]
    public Task<List<CustomerListItemDto>> GetCustomers([FromQuery] string? search, CancellationToken cancellationToken) =>
        customerService.GetCustomers(search, cancellationToken);

    [HttpGet("{id:int}")]
    public Task<CustomerDto> GetCustomer(int id, CancellationToken cancellationToken) =>
        customerService.GetCustomer(id, cancellationToken);

    [HttpPost]
    public Task<Result<CustomerDto>> CreateCustomer(CustomerSaveDto dto, CancellationToken cancellationToken) =>
        customerService.CreateCustomer(dto, cancellationToken);

    [HttpPut("{id:int}")]
    public Task<Result<CustomerDto>> UpdateCustomer(int id, CustomerSaveDto dto, CancellationToken cancellationToken) =>
        customerService.UpdateCustomer(id, dto, cancellationToken);

    [HttpDelete("{id:int}")]
    public Task<Refusal?> DeleteCustomer(int id, CancellationToken cancellationToken) => customerService.DeleteCustomer(id, cancellationToken);

    [HttpPost("{id:int}/addresses")]
    public Task<Result<CustomerDto>> AddAddress(int id, CustomerAddressSaveDto dto, CancellationToken cancellationToken) =>
        customerService.AddAddress(id, dto, cancellationToken);

    [HttpPut("{id:int}/addresses/{customerAddressId:int}")]
    public Task<Result<CustomerDto>> UpdateAddress(int id, int customerAddressId, CustomerAddressSaveDto dto, CancellationToken cancellationToken) =>
        customerService.UpdateAddress(id, customerAddressId, dto, cancellationToken);

    [HttpDelete("{id:int}/addresses/{customerAddressId:int}")]
    public Task<Result<CustomerDto>> DeleteAddress(int id, int customerAddressId, CancellationToken cancellationToken) =>
        customerService.DeleteAddress(id, customerAddressId, cancellationToken);
}
