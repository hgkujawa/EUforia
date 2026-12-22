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
        Did = "did:plc:ooensn4mr5mhznzypvxelfa3", Handle = "demo.eurosky.social", Scope = OAuthClient.Scope, Pds = new("https://eurosky.invalid"),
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
        ? DemoAsync($"app.bsky.feed.getAuthorFeed?filter=posts_and_author_threads&includePins=true&actor={did}", cursor, ct)
        : App.Account.GetAuthorPostsAsync(did, cursor, ct);

    public static async Task<Profile> ProfileAsync(string did, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetProfileAsync(did, ct);
        using var json = await DemoJsonAsync($"app.bsky.actor.getProfile?actor={did}", ct);
        return FeedParser.ParseProfile(json.RootElement);
    }

    public static Task<Profile> OwnProfileAsync() => Demo ? ProfileAsync(DemoSession.Did, default) : App.Account.GetOwnProfileAsync();

    public static async Task<List<UserList>> OwnListsAsync(CancellationToken ct) => Demo
        ? [new($"at://{DemoSession.Did}/app.bsky.graph.list/1", "Rodzina"), new($"at://{DemoSession.Did}/app.bsky.graph.list/2", "Przyjaciele z Krakowa")]
        : await App.Account.GetOwnListsAsync(ct);

    public static async Task<PostThread> ThreadAsync(string uri, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetThreadAsync(uri, ct);
        using var json = await DemoJsonAsync($"app.bsky.feed.getPostThread?depth=1&parentHeight=20&uri={Uri.EscapeDataString(uri)}", ct);
        return FeedParser.ParseThread(json.RootElement);
    }

    public static IRecordWriter Writer => Demo ? new DemoWriter() : App.Account;

    public static Task<string?> ResolveHandleAsync(string handle) => Handles.ResolveAsync(handle);

    // Im Demo-Modus wird nichts veröffentlicht.
    private sealed class DemoWriter : IRecordWriter
    {
        public Task<PostRef> CreateAsync(string collection, System.Text.Json.Nodes.JsonObject record, string? rkey = null) =>
            Task.FromResult(new PostRef($"at://{DemoSession.Did}/{collection}/{rkey ?? Guid.NewGuid().ToString("N")}", "demo"));
        public Task DeleteAsync(string uri) => Task.CompletedTask;
        public Task PinAsync(PostRef? post) => Task.CompletedTask;
        public Task MuteAsync(string did, bool mute) => Task.CompletedTask;
        public async Task<System.Text.Json.Nodes.JsonObject> UploadVideoAsync(Func<Stream> open, string mimeType, IProgress<int>? progress)
        {
            await using var file = open();
            foreach (var percent in new[] { 20, 60, 100 }) { progress?.Report(percent); await Task.Delay(300); }
            return new() { ["$type"] = "blob", ["mimeType"] = "video/mp4", ["size"] = file.Length };
        }
        public Task<System.Text.Json.Nodes.JsonObject> UploadBlobAsync(byte[] data, string mimeType) =>
            Task.FromResult(new System.Text.Json.Nodes.JsonObject { ["$type"] = "blob", ["mimeType"] = mimeType, ["size"] = data.Length });
    }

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

    public static Task<Profile> OwnProfileAsync() => App.Account.GetOwnProfileAsync();

    public static Task<List<UserList>> OwnListsAsync(CancellationToken ct) => App.Account.GetOwnListsAsync(ct);

    public static Task<PostThread> ThreadAsync(string uri, CancellationToken ct) => App.Account.GetThreadAsync(uri, ct);

    public static IRecordWriter Writer => App.Account;

    public static Task<string?> ResolveHandleAsync(string handle) => Handles.ResolveAsync(handle);
#endif
}
