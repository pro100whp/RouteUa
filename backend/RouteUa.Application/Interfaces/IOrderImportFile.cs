using RouteUa.Application.Common;
using RouteUa.Application.Dtos.Import;

namespace RouteUa.Application.Interfaces;

public interface IOrderImportFileReader
{
    Result<ImportTable> Read(Stream file, string fileName);
}

public interface IOrderImportTemplateBuilder
{
    byte[] Build(IReadOnlyList<string> columns, IReadOnlyList<string> productNames);
}
