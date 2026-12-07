namespace RouteUa.Application.RoadEvents;

// Ключовий об'єкт міста з довідника (KeyLocations): Aliases — інші назви через «;».
public record KeyLocationRef(int Id, string Name, string Kind, string? Aliases);

// Прив'язка назви місця з поста («на Дарницькому мосту») до довідника ключових об'єктів.
// Нечіткий пошук: порівнюємо слова за спільним початком, щоб ловити відмінки («Дарницький» ↔ «Дарницькому»).
// Для мостів у тексті має бути слово «міст» (будь-який відмінок) — інакше «станція метро» стала б «мостом Метро».
public static class KeyLocationMatcher
{
    private static readonly string[] BridgeWords = ["міст", "мост", "мості"];

    public static KeyLocationRef? Match(string location, IEnumerable<KeyLocationRef> keyLocations)
    {
        var words = Words(location);
        if (words.Count == 0) return null;
        var mentionsBridge = words.Any(IsBridgeWord);

        // Серед збігів — найконкретніший (найбільше значущих слів у назві: «Подільсько-Воскресенський» перед «Подільський»).
        return keyLocations
            .Where(k => k.Kind != "Bridge" || mentionsBridge)
            .Select(k => (Location: k, Score: Names(k).Select(name => MatchScore(name, words)).Max()))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .Select(x => x.Location)
            .FirstOrDefault();
    }

    private static IEnumerable<string> Names(KeyLocationRef location) =>
        new[] { location.Name }.Concat((location.Aliases ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    // Кількість значущих слів назви, якщо ВСІ вони є в тексті; інакше 0.
    private static int MatchScore(string name, List<string> textWords)
    {
        var nameWords = Words(name).Where(w => !IsBridgeWord(w)).ToList();
        return nameWords.Count > 0 && nameWords.All(n => textWords.Any(t => SameWord(n, t))) ? nameWords.Count : 0;
    }

    // Те саме слово з точністю до закінчення: спільний початок щонайменше (коротше слово − 3) і не менше 4 літер.
    public static bool SameWord(string a, string b)
    {
        if (a == b) return true;
        var common = 0;
        while (common < a.Length && common < b.Length && a[common] == b[common]) common++;
        return common >= Math.Max(4, Math.Min(a.Length, b.Length) - 3);
    }

    private static bool IsBridgeWord(string word) => BridgeWords.Any(word.StartsWith);

    // Слова в нижньому регістрі; дефіс і розділові знаки — роздільники, апостроф уніфікуємо.
    private static List<string> Words(string text) =>
        text.ToLowerInvariant().Replace('’', '\'').Replace('ʼ', '\'')
            .Split([' ', '-', ',', '.', '«', '»', '"', '(', ')', ':', ';', '/', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .ToList();
}
