using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Services;
using RouteUa.Domain.Constants;

namespace RouteUa.Api.Controllers;

// Довідники бізнесу. Переглядати можуть власник і диспетчер (потрібно для замовлень і планування),
// змінювати — лише власник. Атрибут на методі додається до атрибута на класі (мають виконатись обидва).

// Спільні списки для випадаючих меню.
[ApiController]
[Route("api")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class LookupsController(LookupService lookupService) : ControllerBase
{
    [HttpGet("vehicle-types")]
    public Task<List<LookupDto>> GetVehicleTypes(CancellationToken cancellationToken) => lookupService.GetVehicleTypes(cancellationToken);

    [HttpGet("order-statuses")]
    public Task<List<LookupDto>> GetOrderStatuses(CancellationToken cancellationToken) => lookupService.GetOrderStatuses(cancellationToken);
}

[ApiController]
[Route("api/couriers")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class CouriersController(CourierService courierService) : ControllerBase
{
    [HttpGet]
    public Task<List<CourierDto>> GetCouriers(CancellationToken cancellationToken) => courierService.GetCouriers(cancellationToken);

    [HttpPost]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<CourierDto>> CreateCourier(CourierSaveDto dto, CancellationToken cancellationToken) =>
        courierService.CreateCourier(dto, cancellationToken);

    [HttpPut("{id:int}")]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<CourierDto>> UpdateCourier(int id, CourierSaveDto dto, CancellationToken cancellationToken) =>
        courierService.UpdateCourier(id, dto, cancellationToken);
}

[ApiController]
[Route("api/vehicles")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class VehiclesController(VehicleService vehicleService) : ControllerBase
{
    [HttpGet]
    public Task<List<VehicleDto>> GetVehicles(CancellationToken cancellationToken) => vehicleService.GetVehicles(cancellationToken);

    [HttpPost]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<VehicleDto>> CreateVehicle(VehicleSaveDto dto, CancellationToken cancellationToken) =>
        vehicleService.CreateVehicle(dto, cancellationToken);

    [HttpPut("{id:int}")]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<VehicleDto>> UpdateVehicle(int id, VehicleSaveDto dto, CancellationToken cancellationToken) =>
        vehicleService.UpdateVehicle(id, dto, cancellationToken);
}

[ApiController]
[Route("api/products")]
[Authorize(Roles = RoleCodes.OwnerOrDispatcher)]
public class ProductsController(ProductService productService) : ControllerBase
{
    // GET /api/products?activeOnly=true — для форми замовлення.
    [HttpGet]
    public Task<List<ProductDto>> GetProducts([FromQuery] bool activeOnly, CancellationToken cancellationToken) =>
        productService.GetProducts(activeOnly, cancellationToken);

    [HttpPost]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<ProductDto>> CreateProduct(ProductSaveDto dto, CancellationToken cancellationToken) =>
        productService.CreateProduct(dto, cancellationToken);

    [HttpPut("{id:int}")]
    [Authorize(Roles = RoleCodes.Owner)]
    public Task<Result<ProductDto>> UpdateProduct(int id, ProductSaveDto dto, CancellationToken cancellationToken) =>
        productService.UpdateProduct(id, dto, cancellationToken);
}
