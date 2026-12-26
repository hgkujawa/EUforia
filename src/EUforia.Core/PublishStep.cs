using System.Net;

namespace EUforia.Core;

/// <summary>Woran die App beim Veröffentlichen gerade arbeitet. Done von 0 bis 1, null ohne bekannten Fortschritt. CanCancel, solange noch nichts veröffentlicht ist.</summary>
public sealed record PublishStep(string Text, double? Done = null, bool CanCancel = true);

/// <summary>Sendet eine Datei stückweise und meldet nach jedem Stück den gesendeten Anteil.</summary>
internal sealed class ReportingContent(Stream file, Action<double> sent) : HttpContent
{
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        long done = 0;
        for (int read; (read = await file.ReadAsync(buffer, ct)) > 0;)
        {
            await stream.WriteAsync(buffer.AsMemory(0, read), ct);
            done += read;
            sent((double)done / file.Length);
        }
    }

    // Mit bekannter Länge puffert HttpClient die Datei nicht erst im Speicher.
    protected override bool TryComputeLength(out long length) { length = file.Length; return true; }
}
