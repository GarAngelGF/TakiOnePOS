using System.IO;
using Windows.Graphics.Imaging;

namespace TakiOneWUI.Infrastructure.Hardware.Printing;

/// <summary>
/// Convierte imágenes locales a formato raster monocromo ESC/POS estándar (GS v 0: 1D 76 30 00 xL xH yL yH ...)
/// escalado al ancho térmico (máx. 384 px en 58 mm / 512 px en 80 mm) con degradación segura ante errores.
/// </summary>
public static class EscPosRasterEncoder
{
    public const int MaxWidth58Mm = 384;
    public const int MaxWidth80Mm = 512;
    public const int MaxLogoHeightPx = 220;

    public static int ObtenerAnchoMaximoPixeles(short anchoPapelMm) =>
        anchoPapelMm == 58 ? MaxWidth58Mm : MaxWidth80Mm;

    public static (int Width, int Height) CalcularDimensionesEscaladas(
        int originalWidth,
        int originalHeight,
        short anchoPapelMm = 80,
        int maxHeight = MaxLogoHeightPx)
    {
        if (originalWidth <= 0 || originalHeight <= 0)
            return (0, 0);

        var maxWidth = ObtenerAnchoMaximoPixeles(anchoPapelMm);
        var scaleW = (double)maxWidth / originalWidth;
        var scaleH = (double)maxHeight / originalHeight;
        var scale = Math.Min(1.0, Math.Min(scaleW, scaleH));

        var targetWidth = Math.Max(1, (int)Math.Round(originalWidth * scale));
        var targetHeight = Math.Max(1, (int)Math.Round(originalHeight * scale));
        return (targetWidth, targetHeight);
    }

    /// <summary>
    /// Codifica un buffer BGRA8 a comando ESC/POS GS v 0 (modo normal 0x00).
    /// Compone el canal alfa sobre fondo blanco para evitar fondos transparentes en negro.
    /// </summary>
    public static byte[]? EncodeMonochromeRaster(
        byte[]? bgraPixels,
        int width,
        int height,
        byte luminanceThreshold = 160)
    {
        if (bgraPixels is null || width <= 0 || height <= 0)
            return null;

        var expectedLength = (long)width * height * 4L;
        if (bgraPixels.Length < expectedLength)
            return null;

        var bytesPerRow = (width + 7) / 8;
        var output = new byte[8 + (bytesPerRow * height)];

        // GS v 0 m xL xH yL yH
        output[0] = 0x1D;
        output[1] = 0x76;
        output[2] = 0x30;
        output[3] = 0x00;
        output[4] = (byte)(bytesPerRow & 0xFF);
        output[5] = (byte)((bytesPerRow >> 8) & 0xFF);
        output[6] = (byte)(height & 0xFF);
        output[7] = (byte)((height >> 8) & 0xFF);

        for (var y = 0; y < height; y++)
        {
            var rowByteOffset = 8 + (y * bytesPerRow);
            var pixelRowOffset = y * width * 4;

            for (var x = 0; x < width; x++)
            {
                var p = pixelRowOffset + (x * 4);
                var b = bgraPixels[p];
                var g = bgraPixels[p + 1];
                var r = bgraPixels[p + 2];
                var a = bgraPixels[p + 3];

                var alpha = a / 255.0;
                var invAlpha = 1.0 - alpha;
                var rEff = (r * alpha) + (255.0 * invAlpha);
                var gEff = (g * alpha) + (255.0 * invAlpha);
                var bEff = (b * alpha) + (255.0 * invAlpha);

                var luminance = (0.299 * rEff) + (0.587 * gEff) + (0.114 * bEff);
                if (luminance < luminanceThreshold)
                {
                    output[rowByteOffset + (x >> 3)] |= (byte)(0x80 >> (x & 7));
                }
            }
        }

        return output;
    }

    /// <summary>
    /// Carga y convierte un archivo de imagen local usando Windows.Graphics.Imaging.
    /// Si ocurre cualquier error de lectura o decodificación devuelve null para no bloquear el ticket de texto.
    /// </summary>
    public static async Task<byte[]?> TryLoadEscPosRasterFromFileAsync(
        string? absoluteImagePath,
        short anchoPapelMm = 80,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(absoluteImagePath) || !File.Exists(absoluteImagePath))
            return null;

        try
        {
            await using var fileStream = new FileStream(
                absoluteImagePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);

            using var randomStream = fileStream.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(randomStream).AsTask(cancellationToken).ConfigureAwait(false);

            var (targetWidth, targetHeight) = CalcularDimensionesEscaladas(
                (int)decoder.OrientedPixelWidth,
                (int)decoder.OrientedPixelHeight,
                anchoPapelMm);

            if (targetWidth <= 0 || targetHeight <= 0)
                return null;

            var transform = new BitmapTransform
            {
                ScaledWidth = (uint)targetWidth,
                ScaledHeight = (uint)targetHeight,
                InterpolationMode = BitmapInterpolationMode.Fant
            };

            var pixelProvider = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Straight,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage).AsTask(cancellationToken).ConfigureAwait(false);

            var pixels = pixelProvider.DetachPixelData();
            return EncodeMonochromeRaster(pixels, targetWidth, targetHeight);
        }
        catch
        {
            return null;
        }
    }
}
