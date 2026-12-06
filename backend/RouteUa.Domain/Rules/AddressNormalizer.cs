using System.Text.RegularExpressions;

namespace RouteUa.Domain.Rules;

// Приводить назву вулиці й номер будинку до одного вигляду, щоб «вул. Хрещатик» і «вулиця  Хрещатик»
// вважались однією адресою (і в БД не з'являлись дублікати будинків).
public static partial class AddressNormalizer
{
    // Скорочення типу вулиці → повна назва.
    private static readonly Dictionary<string, string> StreetTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["вул."] = "вулиця", ["вул"] = "вулиця",
        ["просп."] = "проспект", ["пр-т"] = "проспект", ["пр."] = "проспект",
        ["бул."] = "бульвар", ["б-р"] = "бульвар",
        ["пров."] = "провулок", ["пл."] = "площа", ["наб."] = "набережна",
        ["шос."] = "шосе", ["узв."] = "узвіз",
    };

    public static string NormalizeStreet(string street)
    {
        // Апостроф: ' ʼ ` ’ — це той самий символ для користувача; зберігаємо звичайний '.
        var text = CollapseSpaces(street.Replace('ʼ', '\'').Replace('’', '\'').Replace('`', '\''));
        // Скорочення пишуть і без пробілу: «вул.Хрещатик» → «вул. Хрещатик».
        text = DotWithoutSpace().Replace(text, ". ");

        var words = text.Split(' ');
        for (var i = 0; i < words.Length; i++)
        {
            if (StreetTypes.TryGetValue(words[i], out var fullName))
            {
                words[i] = fullName;
            }
        }
        return string.Join(' ', words);
    }

    // «12 а» → «12А», «12-а» → «12-А»: номер будинку без зайвих пробілів, літера велика.
    public static string NormalizeHouse(string house)
    {
        return CollapseSpaces(house).Replace(" ", "").ToUpperInvariant();
    }

    private static string CollapseSpaces(string text) => MultipleSpaces().Replace(text.Trim(), " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex MultipleSpaces();

    [GeneratedRegex(@"\.(?=\S)")]
    private static partial Regex DotWithoutSpace();
}
