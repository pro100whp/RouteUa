using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Directories;
using RouteUa.Application.Interfaces;

namespace RouteUa.Application.Services;

// Спільні довідники для випадаючих списків (однакові для всіх бізнесів).
public class LookupService
{
    private readonly IAppDbContext _db;

    public LookupService(IAppDbContext db)
    {
        _db = db;
    }

    public Task<List<LookupDto>> GetVehicleTypes(CancellationToken cancellationToken) =>
        _db.VehicleTypes.OrderBy(t => t.Id)
            .Select(t => new LookupDto(t.Id, t.Name, t.Name))
            .ToListAsync(cancellationToken);

    public Task<List<LookupDto>> GetOrderStatuses(CancellationToken cancellationToken) =>
        _db.OrderStatuses.OrderBy(s => s.Id)
            .Select(s => new LookupDto(s.Id, s.Code, s.Name))
            .ToListAsync(cancellationToken);
}
