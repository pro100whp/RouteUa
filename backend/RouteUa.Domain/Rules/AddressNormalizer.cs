using System.Text.RegularExpressions;

namespace RouteUa.Domain.Rules;

// Щоб «вул. Хрещатик» і «вулиця  Хрещатик» були однією адресою (без дублікатів будинків у БД).
public static partial class AddressNormalizer
{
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
        var text = CollapseSpaces(street.Replace('ʼ', '\'').Replace('’', '\'').Replace('`', '\''));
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
