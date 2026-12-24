using EUforia.Core;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace EUforia;

/// <summary>Bluesky kennt keine PDF-Dateien. Deshalb wird jede Seite ein Bild, gezeichnet von Windows selbst.</summary>
public static class PdfPages
{
    public const string Extension = ".pdf";
    // Längere Seite in Pixeln, so groß, wie Bilder höchstens verschickt werden.
    private const uint Longest = 2000;
    private const int WrongPassword = unchecked((int)0x8007052B);

    /// <summary>Die Bilder aus den gewählten Dateien; bei einer PDF-Datei eines je Seite. Vorbereitet wird erst beim Aufruf.</summary>
    public static async Task<IReadOnlyList<Func<Task<ImageUpload>>>> ExpandAsync(IEnumerable<StorageFile> files)
    {
        List<Func<Task<ImageUpload>>> images = [];
        foreach (var file in files)
        {
            if (!file.FileType.Equals(Extension, StringComparison.OrdinalIgnoreCase)) images.Add(() => ImagePrep.PrepareAsync(file));
            else
            {
                var document = await LoadAsync(file);
                for (uint i = 0; i < document.PageCount; i++)
                {
                    var index = i;
                    images.Add(() => RenderAsync(document, index));
                }
            }
        }
        return images;
    }

    private static async Task<PdfDocument> LoadAsync(StorageFile file)
    {
        try { return await PdfDocument.LoadFromFileAsync(file); }
        catch (Exception e) { throw new EUforiaException(e.HResult == WrongPassword ? Texts.PdfLocked : Texts.PdfUnreadable); }
    }

    private static async Task<ImageUpload> RenderAsync(PdfDocument document, uint index)
    {
        using var page = document.GetPage(index);
        using var stream = new InMemoryRandomAccessStream();
        var scale = Longest / Math.Max(page.Size.Width, page.Size.Height);
        await page.RenderToStreamAsync(stream, new()
        {
            DestinationWidth = (uint)Math.Max(1, Math.Round(page.Size.Width * scale)), DestinationHeight = (uint)Math.Max(1, Math.Round(page.Size.Height * scale)),
            BackgroundColor = Microsoft.UI.Colors.White,
        });
        stream.Seek(0);
        // Den Dateinamen nicht verraten, er kann Privates enthalten.
        return await ImagePrep.PrepareAsync(stream, Longest) with { Alt = Texts.PdfPage((int)index + 1, (int)document.PageCount) };
    }
}
