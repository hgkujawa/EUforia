using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EUforia.Core;

/// <summary>
/// Videos gehen über den Videodienst von Bluesky: Er wandelt sie um, prüft sie und legt sie
/// danach selbst beim eigenen Server ab. Die App erlaubt ihm das mit kurzlebigen Zugangsmarken.
/// </summary>
public static class VideoService
{
    public static readonly Uri Host = new("https://video.bsky.app");
    public const string Did = "did:web:video.bsky.app";

    // Große Videos brauchen bei langsamer Leitung Minuten; abgebrochen wird erst, wenn nichts mehr vorangeht.
    private static readonly HttpClient Uploader = new() { Timeout = Timeout.InfiniteTimeSpan };
    private static readonly TimeSpan Stalled = TimeSpan.FromMinutes(2);

    /// <summary>Lädt das Video hoch und wartet, bis es fertig verarbeitet ist.</summary>
    public static async Task<JsonObject> UploadAsync(HttpClient http, Func<string, string, Task<string>> serviceAuth, string did, string pdsHost,
        Func<Stream> open, string mimeType, IProgress<PublishStep>? progress, CancellationToken ct = default, HttpClient? uploader = null)
    {
        using (var limits = await SendAsync(http, HttpMethod.Get, "app.bsky.video.getUploadLimits",
            await serviceAuth(Did, "app.bsky.video.getUploadLimits"), null, ct))
        {
            if (!limits.RootElement.TryGetProperty("canUpload", out var can) || can.ValueKind != JsonValueKind.True)
                throw new EUforiaException(Message(limits.RootElement) ?? Texts.VideoLimit);
        }

        // Der Videodienst legt das fertige Video in unserem Namen beim eigenen Server ab.
        var token = await serviceAuth($"did:web:{pdsHost}", "com.atproto.repo.uploadBlob");
        var name = $"{Guid.NewGuid():N}.mp4";
        string jobId;
        await using (var file = open())
        {
            using var stalled = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stalled.CancelAfter(Stalled);
            var shown = -1;
            var content = new ReportingContent(file, done =>
            {
                stalled.CancelAfter(Stalled);
                if ((int)(done * 100) is var percent && percent == shown) return;
                shown = percent;
                progress?.Report(new(percent < 100 ? Texts.VideoUploading(percent) : Texts.VideoProcessing(0), percent < 100 ? done : null));
            });
            content.Headers.ContentType = new(mimeType);
            using var started = await SendAsync(uploader ?? Uploader, HttpMethod.Post,
                $"app.bsky.video.uploadVideo?did={Uri.EscapeDataString(did)}&name={name}", token, content, stalled.Token, acceptConflict: true);
            var root = started.RootElement;
            jobId = (root.TryGetProperty("jobStatus", out var status) ? status : root).GetProperty("jobId").GetString()!;
            if (Blob(root) is { } done) return done;
        }

        // Umwandeln dauert je nach Länge einige Sekunden bis Minuten.
        for (var waited = TimeSpan.Zero; waited < TimeSpan.FromMinutes(10); waited += TimeSpan.FromSeconds(1.5))
        {
            await Task.Delay(TimeSpan.FromSeconds(1.5), ct);
            using var json = await SendAsync(http, HttpMethod.Get, $"app.bsky.video.getJobStatus?jobId={Uri.EscapeDataString(jobId)}", token, null, ct);
            var status = json.RootElement.GetProperty("jobStatus");
            if (Blob(json.RootElement) is { } blob) return blob;
            var state = status.TryGetProperty("state", out var s) ? s.GetString() : null;
            if (state == "JOB_STATE_FAILED") throw new EUforiaException(Message(status) ?? Texts.VideoFailed);
            if (status.TryGetProperty("progress", out var p) && p.TryGetInt32(out var percent)) progress?.Report(new(Texts.VideoProcessing(percent), percent > 0 ? percent / 100.0 : null));
        }
        throw new EUforiaException(Texts.VideoFailed);
    }

    private static JsonObject? Blob(JsonElement root)
    {
        var status = root.TryGetProperty("jobStatus", out var s) ? s : root;
        return status.TryGetProperty("state", out var state) && state.GetString() == "JOB_STATE_COMPLETED" && status.TryGetProperty("blob", out var blob)
            ? JsonNode.Parse(blob.GetRawText())!.AsObject()
            : null;
    }

    private static string? Message(JsonElement json) =>
        json.TryGetProperty("message", out var m) && m.GetString() is { Length: > 0 } message ? message
        : json.TryGetProperty("error", out var e) && e.GetString() is { Length: > 0 } error ? error
        : null;

    private static async Task<JsonDocument> SendAsync(HttpClient http, HttpMethod method, string call, string token, HttpContent? content,
        CancellationToken ct, bool acceptConflict = false)
    {
        using var request = new HttpRequestMessage(method, new Uri(Host, $"/xrpc/{call}")) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        // 409: Dieses Video wurde schon hochgeladen, die Antwort nennt den laufenden Auftrag.
        if (response.IsSuccessStatusCode || (acceptConflict && response.StatusCode == HttpStatusCode.Conflict && body.Contains("jobId", StringComparison.Ordinal)))
            return JsonDocument.Parse(body.Length == 0 ? "{}" : body);
        string? message = null;
        try { message = Message(JsonDocument.Parse(body).RootElement); } catch (JsonException) { }
        throw new EUforiaException(message ?? Texts.ServerError(((int)response.StatusCode).ToString()));
    }
}
