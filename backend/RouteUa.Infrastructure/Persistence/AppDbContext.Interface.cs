using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Persistence;

// AppDbContext.cs згенерований scaffold-ом і перезаписується при повторному scaffold.
// Тому зв'язок з інтерфейсом IAppDbContext винесено в окремий файл тієї ж partial-класу:
// усі DbSet-и й SaveChangesAsync уже є в згенерованій частині.
public partial class AppDbContext : IAppDbContext
{
    public void DiscardChanges() => ChangeTracker.Clear();
}
