using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Persistence;

// AppDbContext.cs перезаписується scaffold-ом, тому зв'язок з IAppDbContext — в окремому partial-файлі.
public partial class AppDbContext : IAppDbContext
{
    public void DiscardChanges() => ChangeTracker.Clear();
}
