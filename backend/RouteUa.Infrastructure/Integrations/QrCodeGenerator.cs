using QRCoder;
using RouteUa.Application.Interfaces;

namespace RouteUa.Infrastructure.Integrations;

// QR-код у PNG (бібліотека QRCoder, як у маршрутному листі).
public class QrCodeGenerator : IQrCodeGenerator
{
    public byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(8);
    }
}
