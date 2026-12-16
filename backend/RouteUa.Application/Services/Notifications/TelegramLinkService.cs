using Microsoft.EntityFrameworkCore;
using RouteUa.Application.Dtos.Notifications;
using RouteUa.Application.Exceptions;
using RouteUa.Application.Interfaces;
using RouteUa.Domain.Rules;

namespace RouteUa.Application.Services.Notifications;

public class TelegramLinkService(IAppDbContext db, ICurrentUser currentUser, ITelegramBot bot, IQrCodeGenerator qr)
{
    public async Task<TelegramLinkDto> GetLink(int customerId, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        if (customer.TelegramLinkCode == null)
        {
            customer.TelegramLinkCode = RandomCodes.TelegramLinkCode();
            await db.SaveChangesAsync(cancellationToken);
        }

        var url = $"https://t.me/{await bot.GetUsername(cancellationToken)}?start={customer.TelegramLinkCode}";
        var qrDataUrl = "data:image/png;base64," + Convert.ToBase64String(qr.Png(url));
        return new TelegramLinkDto(url, qrDataUrl, customer.TelegramChatId != null, bot.IsConfigured);
    }

    // Відв'язати: забуваємо чат і міняємо код, щоб старе посилання більше не працювало.
    public async Task<TelegramLinkDto> Unlink(int customerId, CancellationToken cancellationToken)
    {
        var customer = await FindCustomer(customerId, cancellationToken);
        customer.TelegramChatId = null;
        customer.TelegramLinkCode = RandomCodes.TelegramLinkCode();
        await db.SaveChangesAsync(cancellationToken);
        return await GetLink(customerId, cancellationToken);
    }

    private async Task<Domain.Entities.Customer> FindCustomer(int customerId, CancellationToken cancellationToken)
    {
        var businessId = currentUser.GetBusinessId();
        return await db.Customers.FirstOrDefaultAsync(c => c.Id == customerId && c.BusinessId == businessId, cancellationToken)
               ?? throw new NotFoundException("Клієнта не знайдено.");
    }
}

public class TelegramBotUpdateHandler(IAppDbContext db, ITelegramBot bot)
{
    public async Task<long> HandleUpdates(long offset, CancellationToken cancellationToken)
    {
        foreach (var message in await bot.GetUpdates(offset, cancellationToken))
        {
            await Handle(message, cancellationToken);
            offset = Math.Max(offset, message.UpdateId + 1);
        }
        return offset;
    }

    public async Task Handle(TelegramBotMessage message, CancellationToken cancellationToken)
    {
        var parts = message.Text.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var command = parts.Length > 0 ? parts[0].ToLowerInvariant() : "";
        var code = parts.Length > 1 ? parts[1].Trim() : null;

        string reply;
        if (command == "/start" && code != null)
        {
            var customer = await db.Customers.Include(c => c.Business)
                .FirstOrDefaultAsync(c => c.TelegramLinkCode == code, cancellationToken);
            if (customer == null)
                reply = "Посилання застаріло. Попросіть у магазину нове посилання для сповіщень.";
            else
            {
                customer.TelegramChatId = message.ChatId;
                await db.SaveChangesAsync(cancellationToken);
                reply = $"Підключено. Ваш chat id: {message.ChatId}\n" +
                        $"Готово, {customer.FullName}! Тут з'являтимуться сповіщення про доставки від «{customer.Business.Name}». Відписатися — /stop.";
            }
        }
        else if (command == "/start")
            reply = $"Підключено. Ваш chat id: {message.ChatId}";
        else if (command == "/stop")
        {
            var customers = await db.Customers.Where(c => c.TelegramChatId == message.ChatId).ToListAsync(cancellationToken);
            customers.ForEach(c => c.TelegramChatId = null);
            await db.SaveChangesAsync(cancellationToken);
            reply = "Сповіщення вимкнено. Щоб увімкнути знову — відкрийте посилання від магазину.";
        }
        else
            reply = "Це бот сповіщень про доставку. Щоб підписатися, відкрийте посилання або QR-код від магазину.";

        await bot.SendMessage(message.ChatId, reply, cancellationToken);
    }
}

public class DemoTelegramChat(IAppDbContext db)
{
    public const string LinkCode = "demo-artem";

    public async Task<bool> Link(long chatId, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.TelegramLinkCode == LinkCode, cancellationToken);
        if (customer == null) return false;
        if (customer.TelegramChatId != chatId)
        {
            customer.TelegramChatId = chatId;
            await db.SaveChangesAsync(cancellationToken);
        }
        return true;
    }
}
