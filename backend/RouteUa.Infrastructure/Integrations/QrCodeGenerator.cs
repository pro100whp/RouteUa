using QRCoder;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Integrations;

public class QrCodeGenerator : IQrCodeGenerator
{
    public byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
