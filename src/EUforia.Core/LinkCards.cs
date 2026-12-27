using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace EUforia.Core;

/// <summary>Die Vorschaukarte eines Links, wie Bluesky sie unter einem Beitrag zeigt (app.bsky.embed.external).</summary>
public sealed record LinkDraft(string Uri, string Title, string Description, string? ImageUrl)
{
    public string Domain => System.Uri.TryCreate(Uri, UriKind.Absolute, out var u) ? u.Host.StartsWith("www.") ? u.Host[4..] : u.Host : Uri;
}

public static partial class LinkCards
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; EUforia link preview)");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml");
        return client;
    }

    /// <summary>Der erste Link im Text, für den eine Karte in Frage kommt.</summary>
    public static string? FirstLink(string text) => Facets.Links(text).FirstOrDefault();

    /// <summary>Liest Titel, Beschreibung und Bild aus den Open-Graph- oder Twitter-Angaben der Seite.</summary>
    public static LinkDraft? Parse(string html, string uri, Uri page)
    {
        var meta = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match tag in MetaTag().Matches(html))
        {
            string? key = null, content = null;
            foreach (Match attribute in Attribute().Matches(tag.Value))
            {
                var value = attribute.Groups[3].Success ? attribute.Groups[3].Value : attribute.Groups[4].Value;
                switch (attribute.Groups[1].Value.ToLowerInvariant())
                {
                    case "property" or "name": key = value.Trim(); break;
                    case "content": content = WebUtility.HtmlDecode(value).Trim(); break;
                }
            }
            if (key is not null && content is { Length: > 0 }) meta.TryAdd(key, content);
        }
        string? First(params string[] keys) => keys.Select(k => meta.GetValueOrDefault(k)).FirstOrDefault(v => v is { Length: > 0 });

        var title = First("og:title", "twitter:title")
            ?? (TitleTag().Match(html) is { Success: true } t ? WebUtility.HtmlDecode(t.Groups[1].Value).Trim() : null);
        if (string.IsNullOrWhiteSpace(title)) return null;
        var description = First("og:description", "twitter:description", "description") ?? "";
        var image = First("og:image:secure_url", "og:image", "twitter:image", "twitter:image:src");
        var imageUrl = image is not null && System.Uri.TryCreate(page, image, out var resolved) && resolved.Scheme is "http" or "https" ? resolved.ToString() : null;
        return new LinkDraft(uri, Shorten(Collapse(title), 300), Shorten(Collapse(description), 1000), imageUrl);
    }

    /// <summary>Holt die Seite selbst, ohne fremden Dienst dazwischen. null, wenn es keine passende Seite ist.</summary>
    public static async Task<LinkDraft?> FetchAsync(string uri, CancellationToken ct)
    {
        if (!System.Uri.TryCreate(uri, UriKind.Absolute, out var address) || address.Scheme is not ("http" or "https")) return null;
        using var response = await Http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, ct);
        // Statt der Seite kam eine Frage nach Cookies, etwa von consent.youtube.com. Dann hilft bei Videos oEmbed, sonst lieber keine Karte.
        if (IsConsentPage(response.RequestMessage?.RequestUri)) return await FetchYouTubeAsync(address, uri, ct);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml")) return null;
        // Die Angaben stehen im Kopf der Seite; mehr als 1 MB braucht es dafür nicht.
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        var buffer = new byte[1_000_000];
        var length = 0;
        for (int read; length < buffer.Length && (read = await stream.ReadAsync(buffer.AsMemory(length), ct)) > 0;) length += read;
        var encoding = Encoding.UTF8;
        try { if (response.Content.Headers.ContentType?.CharSet is { Length: > 0 } charset) encoding = Encoding.GetEncoding(charset.Trim('"')); }
        catch (ArgumentException) { }
        return Parse(encoding.GetString(buffer, 0, length), uri, response.RequestMessage?.RequestUri ?? address);
    }

    public static bool IsConsentPage(Uri? page) => page?.Host.StartsWith("consent.", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>
    /// YouTube schickt in Europa bei manchen Links (/live/) erst zur Frage nach Cookies. Titel und Bild eines Videos gibt es
    /// auch über oEmbed, ebenfalls direkt von YouTube, dort aber ohne Beschreibung.
    /// </summary>
    private static async Task<LinkDraft?> FetchYouTubeAsync(Uri address, string uri, CancellationToken ct)
    {
        if (Players.Find(address)?.Service.Id.StartsWith("youtube", StringComparison.Ordinal) != true) return null;
        try
        {
            using var json = JsonDocument.Parse(await Http.GetStringAsync("https://www.youtube.com/oembed?format=json&url=" + System.Uri.EscapeDataString(uri), ct));
            if (ParseOEmbed(json.RootElement, uri) is not { } card) return null;
            // Das große Bild hat keine schwarzen Balken, es fehlt aber bei manchen Videos.
            if (card.ImageUrl is { } image && image.Contains("/hqdefault.", StringComparison.Ordinal))
            {
                var large = image.Replace("/hqdefault.", "/maxresdefault.", StringComparison.Ordinal);
                using var request = new HttpRequestMessage(HttpMethod.Head, large);
                using var found = await Http.SendAsync(request, ct);
                if (found.IsSuccessStatusCode) card = card with { ImageUrl = large };
            }
            return card;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException) { return null; }
    }

    /// <summary>Titel, Kanal und Bild aus einer oEmbed-Antwort.</summary>
    public static LinkDraft? ParseOEmbed(JsonElement json, string uri)
    {
        if (FeedParser.Str(json, "title") is not { } title || string.IsNullOrWhiteSpace(title)) return null;
        var image = FeedParser.Str(json, "thumbnail_url") is { } url && url.StartsWith("https://", StringComparison.Ordinal) ? url : null;
        return new(uri, Shorten(Collapse(title), 300), Shorten(Collapse(FeedParser.Str(json, "author_name") ?? ""), 1000), image);
    }

    /// <summary>Das Vorschaubild, höchstens 5 MB; verkleinert wird es danach wie ein eigenes Bild.</summary>
    public static async Task<byte[]?> FetchImageAsync(string uri, CancellationToken ct)
    {
        using var response = await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode || response.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true) return null;
        if (response.Content.Headers.ContentLength > 5_000_000) return null;
        var data = await response.Content.ReadAsByteArrayAsync(ct);
        return data.Length > 5_000_000 ? null : data;
    }

    private static string Collapse(string text) => Whitespace().Replace(text, " ").Trim();

    private static string Shorten(string text, int max) => text.Length <= max ? text : text[..(max - 1)].TrimEnd() + "…";

    [GeneratedRegex(@"<meta\s[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTag();

    [GeneratedRegex(@"([a-zA-Z:-]+)\s*=\s*(""([^""]*)""|'([^']*)')")]
    private static partial Regex Attribute();

    [GeneratedRegex(@"<title[^>]*>([^<]*)</title>", RegexOptions.IgnoreCase)]
    private static partial Regex TitleTag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
