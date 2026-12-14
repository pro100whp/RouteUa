using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Import;

namespace RouteUa.Application.Interfaces;

// Робота з файлами імпорту замовлень. Реалізації — в Infrastructure (ClosedXML для xlsx, власний розбір csv).

// Читає xlsx або csv у просту таблицю «заголовок → текст».
public interface IOrderImportFileReader
{
    Result<ImportTable> Read(Stream file, string fileName);
}

// Створює xlsx-шаблон для заповнення: колонки замовлення + по колонці на кожен товар бізнесу.
public interface IOrderImportTemplateBuilder
{
    byte[] Build(IReadOnlyList<string> columns, IReadOnlyList<string> productNames);
}
