using RouteUa.Application.Dtos.Customers;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Dtos.Orders;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Mappings;

// Ручний мапінг сутностей Domain → DTO (без AutoMapper: видно, яке поле куди йде).
// Навігаційні властивості (VehicleType, Address, User) мають бути завантажені через Include.
public static class DtoMappings
{
    public static CourierDto ToDto(this Courier courier) =>
        new(courier.Id, courier.FullName, courier.Phone, courier.IsActive, courier.User?.Login,
            courier.DefaultShiftStart, courier.DefaultShiftEnd, courier.DefaultVehicleId, courier.DefaultVehicle?.Name);

    public static VehicleDto ToDto(this Vehicle vehicle) =>
        new(vehicle.Id, vehicle.VehicleTypeId, vehicle.VehicleType.Name, vehicle.Name, vehicle.PlateNumber,
            vehicle.CapacityKg, vehicle.CapacitySeats, vehicle.FuelPer100Km, vehicle.IsActive);

    public static ProductDto ToDto(this Product product) =>
        new(product.Id, product.Name, product.UnitWeightKg, product.Price, product.IsActive);

    public static AddressDto ToDto(this Address address, int customerAddressCount) =>
        new(address.Id, address.City, address.Street, address.House, address.Latitude, address.Longitude,
            address.Floors, address.HasLift, address.RiverBank, customerAddressCount);

    public static CustomerAddressDto ToDto(this CustomerAddress customerAddress)
    {
        var address = customerAddress.Address;
        return new CustomerAddressDto(
            customerAddress.Id, address.Id, address.Street, address.House, address.RiverBank, address.HasLift,
            customerAddress.Label, customerAddress.Entrance, customerAddress.Floor, customerAddress.Apartment,
            customerAddress.IsDefault, FormatAddress(customerAddress));
    }

    public static CustomerDto ToDto(this Customer customer) =>
        new(customer.Id, customer.FullName, customer.Phone, customer.Note,
            customer.CustomerAddresses.OrderByDescending(a => a.IsDefault).ThenBy(a => a.Id).Select(a => a.ToDto()).ToList());

    public static OrderListItemDto ToDto(this VwOrderDetail order) =>
        new(order.OrderId, order.DeliveryDate, order.WindowFrom, order.WindowTo,
            order.CustomerName, order.CustomerPhone, order.Street, order.House, order.Apartment, order.Floor,
            order.HasLift, order.RiverBank, order.TotalWeightKg ?? 0, order.TotalItems ?? 0, order.TotalPrice ?? 0,
            order.StatusCode, order.StatusName, order.Latitude, order.Longitude, order.Source, order.RetryNumber);

    // «вулиця Хрещатик, 22, кв. 5, під'їзд 1, поверх 3» — для списків і випадаючих меню.
    public static string FormatAddress(CustomerAddress customerAddress)
    {
        var parts = new List<string> { $"{customerAddress.Address.Street}, {customerAddress.Address.House}" };
        if (!string.IsNullOrEmpty(customerAddress.Apartment)) parts.Add($"кв. {customerAddress.Apartment}");
        if (!string.IsNullOrEmpty(customerAddress.Entrance)) parts.Add($"під'їзд {customerAddress.Entrance}");
        parts.Add($"поверх {customerAddress.Floor}");
        return string.Join(", ", parts);
    }
}
