using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Common;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Application.Mappings;
using RouteUa.Domain.Entities;

namespace RouteUa.Application.Services;

// Товари бізнесу (назва, вага одиниці, ціна). Видалення немає — деактивація (товар є в старих замовленнях).
public class ProductService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUser _currentUser;

    public ProductService(IAppDbContext db, ICurrentUser currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    // activeOnly = true — лише ті, що можна додати в нове замовлення.
    public async Task<List<ProductDto>> GetProducts(bool activeOnly, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var query = _db.Products.Where(p => p.BusinessId == businessId);
        if (activeOnly) query = query.Where(p => p.IsActive);

        var products = await query.OrderByDescending(p => p.IsActive).ThenBy(p => p.Name).ToListAsync(cancellationToken);
        return products.Select(p => p.ToDto()).ToList();
    }

    public async Task<Result<ProductDto>> CreateProduct(ProductSaveDto dto, CancellationToken cancellationToken)
    {
        if (await IsNameTaken(dto.Name, null, cancellationToken)) return NameTaken;
        // Нові записи завжди активні (DEFAULT 1 у БД); деактивація — окремим оновленням.
        var product = new Product { BusinessId = _currentUser.GetBusinessId(), IsActive = true };
        ApplyFields(product, dto);
        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken);

        if (!dto.IsActive)
        {
            product.IsActive = false;
            await _db.SaveChangesAsync(cancellationToken);
        }
        return product.ToDto();
    }

    public async Task<Result<ProductDto>> UpdateProduct(int id, ProductSaveDto dto, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == id && p.BusinessId == businessId, cancellationToken)
                      ?? throw new NotFoundException("Товар не знайдено.");
        if (await IsNameTaken(dto.Name, id, cancellationToken)) return NameTaken;
        // Зміна ціни не зачіпає старі замовлення: там ціна збережена в OrderItems.UnitPrice.
        ApplyFields(product, dto);
        product.IsActive = dto.IsActive;
        await _db.SaveChangesAsync(cancellationToken);
        return product.ToDto();
    }

    private static readonly Refusal NameTaken = Refusal.Conflict("Товар з такою назвою вже є.");

    private Task<bool> IsNameTaken(string name, int? exceptId, CancellationToken cancellationToken)
    {
        var businessId = _currentUser.GetBusinessId();
        var trimmed = name.Trim();
        return _db.Products.AnyAsync(p => p.BusinessId == businessId && p.Name == trimmed && p.Id != exceptId, cancellationToken);
    }

    private static void ApplyFields(Product product, ProductSaveDto dto)
    {
        product.Name = dto.Name.Trim();
        product.UnitWeightKg = dto.UnitWeightKg;
        product.Price = dto.Price;
    }
}
