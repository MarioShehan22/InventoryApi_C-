using ZXing;
using ZXing.Common;

namespace InventoryApi.Services;

public static class BarcodeService
{
    /// <summary>Creates a Code128 barcode or QR code as an SVG image.</summary>
    public static string CreateSvg(string content, bool qr, int width, int height)
    {
        var writer = new BarcodeWriterSvg
        {
            Format = qr ? BarcodeFormat.QR_CODE : BarcodeFormat.CODE_128,
            Options = new EncodingOptions
            {
                Width = width,
                Height = height,
                Margin = 2
            }
        };

        return writer.Write(content).Content;
    }
}
