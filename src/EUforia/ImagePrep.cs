using EUforia.Core;
using Windows.Graphics.Imaging;
using Windows.Storage;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage.Streams;

namespace EUforia;

/// <summary>
/// Macht aus einer Bilddatei ein JPEG, das Bluesky annimmt: höchstens 2000 Pixel und 1 MB.
/// Neu kodiert, damit Standort und andere Metadaten der Kamera nicht mitgeschickt werden.
/// </summary>
public static class ImagePrep
{
    public static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp", ".heic", ".avif"];

    public static async Task<ImageUpload> PrepareAsync(StorageFile file, uint maxSize = 2000)
    {
        using var source = await file.OpenReadAsync();
        return await PrepareAsync(source, maxSize);
    }

    /// <summary>Für das Vorschaubild einer Linkkarte: geladene Bytes, kleiner gerechnet.</summary>
    public static async Task<ImageUpload> PrepareAsync(byte[] data, uint maxSize)
    {
        using var source = new InMemoryRandomAccessStream();
        await source.WriteAsync(data.AsBuffer());
        source.Seek(0);
        return await PrepareAsync(source, maxSize);
    }

    /// <summary>Für ein Bild aus der Zwischenablage.</summary>
    public static async Task<ImageUpload> PrepareAsync(RandomAccessStreamReference bitmap)
    {
        using var source = await bitmap.OpenReadAsync();
        return await PrepareAsync(source, 2000);
    }

    internal static async Task<ImageUpload> PrepareAsync(IRandomAccessStream source, uint maxSize)
    {
        var decoder = await BitmapDecoder.CreateAsync(source);
        var turned = decoder.OrientedPixelWidth != decoder.PixelWidth;
        var longest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);

        for (var size = Math.Min(maxSize, longest); ; size = size * 3 / 4)
        {
            var scale = (double)size / longest;
            uint width = Math.Max(1, (uint)Math.Round(decoder.PixelWidth * scale)), height = Math.Max(1, (uint)Math.Round(decoder.PixelHeight * scale));
            var transform = new BitmapTransform { ScaledWidth = width, ScaledHeight = height, InterpolationMode = BitmapInterpolationMode.Fant };
            var pixels = await ReadAsync(BitmapAlphaMode.Premultiplied);
            // Manche Programme kopieren Bilder mit leerem Alphakanal; ganz durchsichtig ist nie gemeint.
            if (IsClear(pixels)) pixels = await ReadAsync(BitmapAlphaMode.Ignore);
            if (turned) (width, height) = (height, width);
            OnWhite(pixels);

            foreach (var quality in new[] { 0.9, 0.8, 0.7 })
            {
                var data = await EncodeAsync(pixels, width, height, quality);
                if (data.Length <= PostActions.MaxImageBytes) return new(data, "image/jpeg", (int)width, (int)height, "");
            }
            if (size < 300) throw new EUforiaException(Texts.ImageUnreadable);

            async Task<byte[]> ReadAsync(BitmapAlphaMode alpha) => (await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, alpha, transform,
                ExifOrientationMode.RespectExifOrientation, ColorManagementMode.ColorManageToSRgb)).DetachPixelData();
        }
    }

    private static bool IsClear(byte[] pixels)
    {
        for (var i = 3; i < pixels.Length; i += 4)
            if (pixels[i] != 0) return false;
        return true;
    }

    // JPEG kennt keine Transparenz, durchsichtige Stellen werden weiß statt schwarz.
    private static void OnWhite(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var clear = 255 - pixels[i + 3];
            if (clear == 0) continue;
            pixels[i] = (byte)(pixels[i] + clear);
            pixels[i + 1] = (byte)(pixels[i + 1] + clear);
            pixels[i + 2] = (byte)(pixels[i + 2] + clear);
            pixels[i + 3] = 255;
        }
    }

    private static async Task<byte[]> EncodeAsync(byte[] pixels, uint width, uint height, double quality)
    {
        using var target = new InMemoryRandomAccessStream();
        var options = new BitmapPropertySet { ["ImageQuality"] = new BitmapTypedValue(quality, Windows.Foundation.PropertyType.Single) };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, target, options);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore, width, height, 96, 96, pixels);
        await encoder.FlushAsync();
        var data = new byte[target.Size];
        target.Seek(0);
        await target.AsStreamForRead().ReadExactlyAsync(data);
        return data;
    }
}
