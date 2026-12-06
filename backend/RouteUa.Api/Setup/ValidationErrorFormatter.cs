using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace RouteUa.Api.Setup;

// Перетворює помилки валідації запиту на відповідь { error, details } українською.
// Тексти з атрибутів DTO ([Required(ErrorMessage = "...")]) беремо як є,
// а технічні англійські повідомлення серіалізатора JSON замінюємо своїми.
public static class ValidationErrorFormatter
{
    public static IActionResult CreateResponse(ActionContext context)
    {
        var details = new List<string>();
        foreach (var (key, entry) in context.ModelState)
        {
            foreach (var error in entry.Errors)
            {
                details.Add(Describe(key, error));
            }
        }
        // Якщо тіло запиту взагалі не розібрано — ASP.NET додає ще «The request field is required.»; воно зайве.
        details.RemoveAll(text => text.StartsWith("The ") && text.EndsWith(" field is required."));

        return new BadRequestObjectResult(new
        {
            error = "Перевірте введені дані.",
            details = details.Distinct().DefaultIfEmpty("Некоректний формат запиту.").ToList(),
        });
    }

    private static string Describe(string key, ModelError error)
    {
        // Порожній ключ — тіло запиту відсутнє взагалі.
        if (string.IsNullOrEmpty(key))
        {
            return "Тіло запиту порожнє або має некоректний формат.";
        }
        // Ключі виду "$.floor" — помилка розбору JSON (наприклад, текст замість числа).
        if (key.StartsWith('$'))
        {
            var field = key.TrimStart('$', '.');
            return string.IsNullOrEmpty(field)
                ? "Некоректний формат даних (JSON)."
                : $"Поле «{field}» має некоректний формат.";
        }
        return string.IsNullOrEmpty(error.ErrorMessage) ? $"Некоректне значення поля «{key}»." : error.ErrorMessage;
    }
}
