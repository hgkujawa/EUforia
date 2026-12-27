namespace EUforia;

/// <summary>Findet die DID zu einem Handle.</summary>
public static class Handles
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10), DefaultRequestHeaders = { { "User-Agent", "EUforia/1.4.0" } } };

    /// <summary>Null, wenn es das Handle nicht gibt. Das geht ohne Anmeldung über den öffentlichen Dienst von Bluesky.</summary>
    public static async Task<string?> ResolveAsync(string handle)
    {
        using var response = await Http.GetAsync($"https://public.api.bsky.app/xrpc/com.atproto.identity.resolveHandle?handle={Uri.EscapeDataString(handle)}");
        if (!response.IsSuccessStatusCode) return null;
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("did", out var did) ? did.GetString() : null;
    }

    /// <summary>Konten, deren Name oder Handle zur Suche passt; ebenfalls ohne Anmeldung über den öffentlichen Dienst.</summary>
    public static async Task<EUforia.Core.PeoplePage> SearchAsync(string query, string? cursor, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.actor.searchActors?limit=50&q={Uri.EscapeDataString(query)}", cursor, ct);
        return EUforia.Core.PeoplePage.ParseSearch(json.RootElement);
    }

    /// <summary>Wem ein Beitrag gefällt oder wer ihn geteilt hat. Das ist öffentlich und braucht keine Erlaubnis bei der Anmeldung.</summary>
    public static async Task<EUforia.Core.PeoplePage> ReactionsAsync(string postUri, bool reposts, string? cursor, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.feed.{(reposts ? "getRepostedBy" : "getLikes")}?limit=100&uri={Uri.EscapeDataString(postUri)}", cursor, ct);
        return reposts ? EUforia.Core.PeoplePage.Parse(json.RootElement, "repostedBy") : EUforia.Core.PeoplePage.ParseLikes(json.RootElement);
    }

    /// <summary>Follower oder Gefolgte ohne Anmeldung; Konten, die sich nur Angemeldeten zeigen, fehlen darin.</summary>
    public static async Task<EUforia.Core.PeoplePage> PeopleAsync(string did, bool follows, string? cursor, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.graph.{(follows ? "getFollows" : "getFollowers")}?limit=100&actor={Uri.EscapeDataString(did)}", cursor, ct);
        return EUforia.Core.PeoplePage.Parse(json.RootElement, follows ? "follows" : "followers");
    }

    /// <summary>Worüber gerade am meisten geschrieben wird. Mehr als nötig: gezeigt werden nur die größten, und stummgeschaltete fallen weg.</summary>
    public static async Task<IReadOnlyList<EUforia.Core.Topic>> TopicsAsync(CancellationToken ct)
    {
        using var json = await JsonAsync("app.bsky.unspecced.getTrends?limit=10", null, ct);
        return EUforia.Core.Topic.Parse(json.RootElement);
    }

    /// <summary>Die Feeds, die ein Konto anbietet.</summary>
    public static async Task<IReadOnlyList<EUforia.Core.FeedInfo>> FeedsOfAsync(string did, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.feed.getActorFeeds?limit=100&actor={Uri.EscapeDataString(did)}", null, ct);
        return EUforia.Core.FeedParser.ParseFeeds(json.RootElement);
    }

    public static async Task<IReadOnlyList<EUforia.Core.StarterPack>> StarterPacksOfAsync(string did, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.graph.getActorStarterPacks?limit=100&actor={Uri.EscapeDataString(did)}", null, ct);
        return EUforia.Core.StarterPack.ParseAll(json.RootElement);
    }

    public static async Task<EUforia.Core.StarterPack?> StarterPackAsync(string uri, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.graph.getStarterPack?starterPack={Uri.EscapeDataString(uri)}", null, ct);
        return EUforia.Core.StarterPack.ParseOne(json.RootElement);
    }

    public static async Task<EUforia.Core.PeoplePage> ListPeopleAsync(string list, string? cursor, CancellationToken ct)
    {
        using var json = await JsonAsync($"app.bsky.graph.getList?limit=100&list={Uri.EscapeDataString(list)}", cursor, ct);
        return EUforia.Core.PeoplePage.ParseList(json.RootElement);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string?> ratingServices = [];

    /// <summary>Der Betreiber eines Feeds, wenn er Rückmeldungen annimmt und das schon bekannt ist.</summary>
    public static string? RatingServiceOf(string? feedUri) => feedUri is null ? null : ratingServices.GetValueOrDefault(feedUri);

    /// <summary>Fragt einmal je Feed, ob er Rückmeldungen annimmt. Ohne Antwort fehlen nur die beiden Menüpunkte.</summary>
    public static async Task LearnFeedAsync(string feedUri)
    {
        if (!ratingServices.TryAdd(feedUri, null)) return;
        try
        {
            using var json = await JsonAsync($"app.bsky.feed.getFeedGenerators?feeds={Uri.EscapeDataString(feedUri)}", null, default);
            ratingServices[feedUri] = EUforia.Core.FeedRating.ServiceOf(json.RootElement);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { ratingServices.TryRemove(feedUri, out _); }
    }

    private static async Task<System.Text.Json.JsonDocument> JsonAsync(string call, string? cursor, CancellationToken ct) =>
        System.Text.Json.JsonDocument.Parse(await Http.GetStringAsync("https://public.api.bsky.app/xrpc/" + call
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct));

    /// <summary>Schnelle Vorschläge, während jemand noch tippt.</summary>
    public static Task<IReadOnlyList<EUforia.Core.Profile>> SuggestAsync(string query, CancellationToken ct) => ActorsAsync("searchActorsTypeahead", query, ct);

    private static async Task<IReadOnlyList<EUforia.Core.Profile>> ActorsAsync(string method, string query, CancellationToken ct)
    {
        using var response = await Http.GetAsync($"https://public.api.bsky.app/xrpc/app.bsky.actor.{method}?limit=6&q={Uri.EscapeDataString(query)}", ct);
        if (!response.IsSuccessStatusCode) return [];
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        return EUforia.Core.FeedParser.ParseActors(json.RootElement);
    }
}
