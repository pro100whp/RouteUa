using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RouteUa.Application.Dtos;
using RouteUa.Application.Interfaces;

namespace RouteUa.Application.Services;

// Перевіряє, що БД доступна: робить простий запит (кількість замовлень).
public class DatabaseHealthService
{
    private readonly IAppDbContext _db;
    private readonly ILogger<DatabaseHealthService> _logger;

    public DatabaseHealthService(IAppDbContext db, ILogger<DatabaseHealthService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<DatabaseHealthDto> CheckDatabase(CancellationToken cancellationToken)
    {
        try
        {
            var ordersCount = await _db.Orders.CountAsync(cancellationToken);
            return new DatabaseHealthDto("ok", ordersCount, null);
        }
        catch (Exception exception)
        {
            // Тут свідомо ловимо будь-яку помилку: завдання перевірки — сказати «БД недоступна»,
            // а не впасти. Подробиці пишемо в лог, користувачу — зрозумілий текст.
            _logger.LogWarning(exception, "Перевірка БД не пройшла");
            return new DatabaseHealthDto("error", null,
                "Немає з'єднання з базою даних. Перевірте, що контейнер SQL Server запущено (docker compose up -d).");
        }
    }
}
