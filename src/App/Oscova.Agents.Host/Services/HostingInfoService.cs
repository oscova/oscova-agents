using QRCoder;

namespace Oscova.Agents.Host.Services;

/// <summary>
/// Renders QR codes for settings screens.
/// </summary>
public sealed class HostingInfoService
{
    /// <summary>
    /// Generates a PNG QR code as base64 for the supplied URL.
    /// </summary>
    public string GenerateQrCodeBase64(string url)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var qrCodeData = qrGenerator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        using var qrCode = new PngByteQRCode(qrCodeData);

        byte[] qrCodeImage = qrCode.GetGraphic(20);
        return Convert.ToBase64String(qrCodeImage);
    }
}
