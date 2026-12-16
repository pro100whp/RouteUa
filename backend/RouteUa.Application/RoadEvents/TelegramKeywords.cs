namespace RouteUa.Application.RoadEvents;

// У ШІ шлемо лише пости з ключовими словами — не витрачаємо ліміт Groq; слова — корені, щоб ловити відмінки.
public static class TelegramKeywords
{
    public static readonly string[] Words =
    [
        "міст", "мости", "перекрит", "ДТП", "затор", "рух ускладнено", "рух обмежено", "ремонт дороги", "аварія", "пробк",
    ];

    // «міст» ловить і «місто» — такі пости відсіє ШІ; головне — не пропустити справжні події.
    public static bool Matches(string text) =>
        Words.Any(word => text.Contains(word, StringComparison.OrdinalIgnoreCase));
}
