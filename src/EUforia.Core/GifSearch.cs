using System.Text.Json;

namespace EUforia.Core;

/// <summary>Ein GIF aus der Suche von KLIPY: kleine Vorschau für die Auswahl, das eigentliche GIF für den Beitrag.</summary>
public sealed record GifItem(string Title, string PreviewUrl, string GifUrl, int Width, int Height, string? Mp4Slug, string? WebmSlug, string? StillUrl)
{
    /// <summary>
    /// So, wie Bluesky GIFs speichert: als Link zum GIF mit Maßen und den Namen der Videofassungen,
    /// Alternativtext in der Beschreibung ("Alt: " eigener, "ALT: " der von KLIPY).
    /// </summary>
    public LinkDraft ToLinkDraft(string alt)
    {
        alt = alt.Trim();
        var uri = $"{GifUrl}?hh={Height}&ww={Width}";
        if (Mp4Slug is not null) uri += "&mp4=" + Uri.EscapeDataString(Mp4Slug);
        if (WebmSlug is not null) uri += "&webm=" + Uri.EscapeDataString(WebmSlug);
        return new LinkDraft(uri, alt.Length > 0 ? alt : Title, alt.Length > 0 ? "Alt: " + alt : "ALT: " + Title, StillUrl);
    }
}

public static class GifSearch
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    // Zufällig je Start: KLIPY verlangt eine Kennung, erfährt so aber nichts über das Konto.
    private static readonly string Customer = Guid.NewGuid().ToString("N");

    public const int PageSize = 30;

    /// <summary>Ohne Suchbegriff die aktuell beliebten GIFs. page beginnt bei 1.</summary>
    public static async Task<(List<GifItem> Items, bool HasNext)> SearchAsync(string key, string? query, int page, string locale, CancellationToken ct)
    {
        var path = string.IsNullOrWhiteSpace(query) ? "trending" : "search";
        var url = $"https://api.klipy.com/api/v1/{Uri.EscapeDataString(key)}/gifs/{path}?page={page}&per_page={PageSize}" +
            $"&customer_id={Customer}&locale={Uri.EscapeDataString(locale)}&content_filter=low" +
            (string.IsNullOrWhiteSpace(query) ? "" : "&q=" + Uri.EscapeDataString(query.Trim()));
        using var response = await Http.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return Parse(json.RootElement);
    }

    public static (List<GifItem> Items, bool HasNext) Parse(JsonElement root)
    {
        if (!root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return ([], false);
        var items = new List<GifItem>();
        if (data.TryGetProperty("data", out var list) && list.ValueKind == JsonValueKind.Array)
            foreach (var item in list.EnumerateArray())
            {
                // Werbung und andere Arten gehören nicht in die Auswahl.
                if (item.TryGetProperty("type", out var type) && type.GetString() != "gif") continue;
                if (!item.TryGetProperty("file", out var file)) continue;
                var gif = Format(file, "md", "gif") ?? Format(file, "hd", "gif");
                var preview = Format(file, "sm", "gif") ?? gif;
                if (gif is not { } g || preview is not { } p) continue;
                items.Add(new GifItem(
                    item.TryGetProperty("title", out var t) && t.GetString() is { Length: > 0 } title ? title : "GIF",
                    p.Url, g.Url, g.Width, g.Height, Slug(Format(file, "md", "mp4")?.Url), Slug(Format(file, "md", "webm")?.Url), Format(file, "md", "jpg")?.Url));
            }
        return (items, data.TryGetProperty("has_next", out var next) && next.ValueKind == JsonValueKind.True);
    }

    private static (string Url, int Width, int Height)? Format(JsonElement file, string size, string kind) =>
        file.TryGetProperty(size, out var s) && s.TryGetProperty(kind, out var f) && f.TryGetProperty("url", out var u) && u.GetString() is { Length: > 0 } url
            ? (url, f.TryGetProperty("width", out var w) && w.TryGetInt32(out var wi) ? wi : 0, f.TryGetProperty("height", out var h) && h.TryGetInt32(out var hi) ? hi : 0)
            : null;

    private static string? Slug(string? url)
    {
        if (url is null) return null;
        var name = url[(url.LastIndexOf('/') + 1)..];
        var dot = name.LastIndexOf('.');
        return dot > 0 ? name[..dot] : null;
    }
}
