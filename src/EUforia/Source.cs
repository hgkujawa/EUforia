using EUforia.Core;

namespace EUforia;

/// <summary>Woher die Seiten ihre Beiträge holen: vom angemeldeten Konto oder im Demo-Modus aus öffentlichen Daten.</summary>
public static class Source
{
#if DEBUG
    // "EUforia.exe --demo" zeigt öffentliche Beiträge, um die Oberfläche ohne Konto zu prüfen.
    public static readonly bool Demo = Environment.GetCommandLineArgs().Contains("--demo");

    public static Session DemoSession => new()
    {
        Did = "did:plc:demo", Handle = "demo.eurosky.social", Scope = OAuthClient.Scope, Pds = new("https://eurosky.invalid"),
        TokenEndpoint = new("https://eurosky.invalid"), DpopKey = new DpopKey().Export(), AccessToken = "", RefreshToken = "",
        ExpiresAt = DateTimeOffset.MaxValue,
    };

    public static string? CurrentDid => App.Account.Session?.Did;

    public static Task<TimelinePage> TimelineAsync(string? cursor, CancellationToken ct) => Demo
        ? DemoAsync("app.bsky.feed.getFeed?feed=at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.generator/whats-hot", cursor, ct)
        : App.Account.GetTimelineAsync(cursor, ct);

    public static Task<TimelinePage> FeedAsync(string uri, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.getFeed?feed={Uri.EscapeDataString(uri)}", cursor, ct)
        : App.Account.GetFeedAsync(uri, App.Store.Settings.Languages, cursor, ct);

    public static async Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct)
    {
        if (!Demo) return await App.Account.FindFeedsAsync(query, ct);
        using var json = await DemoJsonAsync($"app.bsky.unspecced.getPopularFeedGenerators?limit=30&query={Uri.EscapeDataString(query)}", ct);
        return FeedParser.ParseFeeds(json.RootElement);
    }

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.searchPosts?q={Uri.EscapeDataString(query)}", cursor, ct)
        : App.Account.SearchAsync(query, cursor, ct);

    public static Task<TimelinePage> AuthorPostsAsync(string did, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.getAuthorFeed?filter=posts_and_author_threads&actor={DemoActor(did)}", cursor, ct)
        : App.Account.GetAuthorPostsAsync(did, cursor, ct);

    public static async Task<Profile> ProfileAsync(string did, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetProfileAsync(did, ct);
        using var json = await DemoJsonAsync($"app.bsky.actor.getProfile?actor={DemoActor(did)}", ct);
        return FeedParser.ParseProfile(json.RootElement);
    }

    private static string DemoActor(string did) => did == DemoSession.Did ? "eurosky.social" : did;

    private static async Task<TimelinePage> DemoAsync(string call, string? cursor, CancellationToken ct)
    {
        using var json = await DemoJsonAsync($"{call}&limit=50{(cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}")}", ct);
        return FeedParser.Parse(json.RootElement);
    }

    private static async Task<System.Text.Json.JsonDocument> DemoJsonAsync(string call, CancellationToken ct)
    {
        using var http = new HttpClient { DefaultRequestHeaders = { { "Accept-Language", "de,pl" }, { "User-Agent", "EUforia/0.1" } } };
        return System.Text.Json.JsonDocument.Parse(await http.GetStringAsync($"https://api.bsky.app/xrpc/{call}", ct));
    }
#else
    public const bool Demo = false;

    public static Session? DemoSession => null;

    public static string? CurrentDid => App.Account.Session?.Did;

    public static Task<TimelinePage> TimelineAsync(string? cursor, CancellationToken ct) => App.Account.GetTimelineAsync(cursor, ct);

    public static Task<TimelinePage> FeedAsync(string uri, string? cursor, CancellationToken ct) =>
        App.Account.GetFeedAsync(uri, App.Store.Settings.Languages, cursor, ct);

    public static Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct) => App.Account.FindFeedsAsync(query, ct);

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => App.Account.SearchAsync(query, cursor, ct);

    public static Task<TimelinePage> AuthorPostsAsync(string did, string? cursor, CancellationToken ct) => App.Account.GetAuthorPostsAsync(did, cursor, ct);

    public static Task<Profile> ProfileAsync(string did, CancellationToken ct) => App.Account.GetProfileAsync(did, ct);
#endif
}
