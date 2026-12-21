using EUforia.Core;

namespace EUforia;

/// <summary>Woher die Seiten ihre Beiträge holen: vom angemeldeten Konto oder im Demo-Modus aus öffentlichen Daten.</summary>
public static class Source
{
#if DEBUG
    // "EUforia.exe --demo" zeigt öffentliche Beiträge, um die Oberfläche ohne Konto zu prüfen.
    public static readonly bool Demo = Environment.GetCommandLineArgs().Contains("--demo");

    public static string? CurrentDid => Demo ? "demo" : App.Account.Session?.Did;

    public static Task<TimelinePage> TimelineAsync(string? cursor, CancellationToken ct) => Demo
        ? DemoAsync("app.bsky.feed.getFeed?feed=at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.generator/whats-hot", cursor, ct)
        : App.Account.GetTimelineAsync(cursor, ct);

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.searchPosts?q={Uri.EscapeDataString(query)}", cursor, ct)
        : App.Account.SearchAsync(query, cursor, ct);

    private static async Task<TimelinePage> DemoAsync(string call, string? cursor, CancellationToken ct)
    {
        using var http = new HttpClient { DefaultRequestHeaders = { { "Accept-Language", "de,pl" }, { "User-Agent", "EUforia/0.1" } } };
        using var json = System.Text.Json.JsonDocument.Parse(await http.GetStringAsync(
            $"https://api.bsky.app/xrpc/{call}&limit=50{(cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}")}", ct));
        return FeedParser.Parse(json.RootElement);
    }
#else
    public const bool Demo = false;

    public static string? CurrentDid => App.Account.Session?.Did;

    public static Task<TimelinePage> TimelineAsync(string? cursor, CancellationToken ct) => App.Account.GetTimelineAsync(cursor, ct);

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => App.Account.SearchAsync(query, cursor, ct);
#endif
}
