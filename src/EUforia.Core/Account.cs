using System.Net;
using System.Text.Json;

namespace EUforia.Core;

public interface ISessionStore
{
    Session? Load();
    void Save(Session session);
    void Clear();
}

/// <summary>Hält die Anmeldung und ruft damit den Server des Kontos auf.</summary>
public sealed class Account
{
    private readonly HttpClient http;
    private readonly ISessionStore store;
    private readonly OAuthClient oauth;
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? nonce;
    private (string Did, Profile Profile)? knownProfile;

    public Account(HttpClient http, ISessionStore store)
    {
        (this.http, this.store, oauth) = (http, store, new(http));
        var saved = store.Load();
        if (saved?.Scope == OAuthClient.Scope) Session = saved;
        else PreviousHandle = saved?.Handle;
    }

    public Session? Session { get; private set; }

    /// <summary>Gesetzt, wenn die gespeicherte Anmeldung für die Funktionen dieser Version nicht mehr reicht.</summary>
    public string? PreviousHandle { get; private set; }

    /// <summary>An- oder abgemeldet.</summary>
    public event Action? Changed;

    public async Task SignInAsync(string handle, ICallbackListener listener, Func<Uri, Task> openBrowser, CancellationToken ct = default)
    {
        var session = await oauth.SignInAsync(handle, listener, openBrowser, ct);
        store.Save(session);
        Session = session;
        PreviousHandle = null;
        nonce = null;
        Changed?.Invoke();
    }

    public async Task SignOutAsync()
    {
        var old = Session;
        Forget();
        if (old is null) return;
        // Lokal ist man schon abgemeldet, der Widerruf beim Server ist ein Extra.
        try { await oauth.RevokeAsync(old); }
        catch (Exception e) when (e is HttpRequestException or EUforiaException or TaskCanceledException) { }
    }

    public Task<TimelinePage> GetTimelineAsync(string? cursor, CancellationToken ct = default) =>
        GetPostsAsync("app.bsky.feed.getTimeline?limit=50", cursor, ct);

    /// <summary>Beiträge eines Feeds. Manche Feeds richten sich nach den übergebenen Sprachen.</summary>
    public Task<TimelinePage> GetFeedAsync(string uri, IReadOnlyList<string> languages, string? cursor, CancellationToken ct = default) =>
        GetPostsAsync($"app.bsky.feed.getFeed?limit=50&feed={Uri.EscapeDataString(uri)}", cursor, ct, languages);

    /// <summary>Beliebte Feeds, mit Suchtext die passenden.</summary>
    public async Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct = default)
    {
        using var json = await GetAsync("/xrpc/app.bsky.unspecced.getPopularFeedGenerators?limit=30"
            + (query.Length == 0 ? "" : $"&query={Uri.EscapeDataString(query)}"), ct);
        return FeedParser.ParseFeeds(json.RootElement);
    }

    public Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct = default) =>
        GetPostsAsync($"app.bsky.feed.searchPosts?limit=50&q={Uri.EscapeDataString(query)}", cursor, ct);

    /// <summary>Eigene Beiträge eines Kontos samt Antworten auf sich selbst und Weitergegebenem.</summary>
    public Task<TimelinePage> GetAuthorPostsAsync(string did, string? cursor, CancellationToken ct = default) =>
        GetPostsAsync($"app.bsky.feed.getAuthorFeed?limit=50&filter=posts_and_author_threads&actor={Uri.EscapeDataString(did)}", cursor, ct);

    public async Task<Profile> GetProfileAsync(string did, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.actor.getProfile?actor={Uri.EscapeDataString(did)}", ct);
        return FeedParser.ParseProfile(json.RootElement);
    }

    /// <summary>Das eigene Profil für die Menüspalte, wird nur einmal geladen.</summary>
    public async Task<Profile> GetOwnProfileAsync(CancellationToken ct = default)
    {
        var did = Session?.Did ?? throw new SessionExpiredException();
        if (knownProfile is { } known && known.Did == did) return known.Profile;
        var profile = await GetProfileAsync(did, ct);
        knownProfile = (did, profile);
        return profile;
    }

    private async Task<TimelinePage> GetPostsAsync(string call, string? cursor, CancellationToken ct, IReadOnlyList<string>? languages = null)
    {
        using var json = await GetAsync($"/xrpc/{call}" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct, languages);
        return FeedParser.Parse(json.RootElement);
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken ct, IReadOnlyList<string>? languages = null)
    {
        // Refresh-Tokens gelten nur einmal, deshalb darf immer nur ein Aufruf gleichzeitig laufen.
        await gate.WaitAsync(ct);
        try
        {
            var refreshed = false;
            var nonceRetried = false;
            while (true)
            {
                var session = Session ?? throw new SessionExpiredException();
                if (session.ExpiresAt < DateTimeOffset.UtcNow.AddSeconds(30) && !refreshed)
                {
                    await RefreshAsync(session);
                    refreshed = true;
                    continue;
                }

                var uri = new Uri(session.Pds, path);
                using var key = new DpopKey(session.DpopKey);
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.TryAddWithoutValidation("Authorization", $"DPoP {session.AccessToken}");
                request.Headers.Add("DPoP", key.CreateProof(HttpMethod.Get, uri, nonce, session.AccessToken));
                if (languages is { Count: > 0 }) request.Headers.TryAddWithoutValidation("Accept-Language", string.Join(',', languages));
                using var response = await http.SendAsync(request, ct);
                if (response.Headers.TryGetValues("DPoP-Nonce", out var values)) nonce = values.First();

                var body = await response.Content.ReadAsStringAsync(ct);
                if (response.IsSuccessStatusCode) return JsonDocument.Parse(body);

                var error = OAuthClient.ErrorCode(body);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    var needsNonce = error == "use_dpop_nonce"
                        || response.Headers.WwwAuthenticate.ToString().Contains("use_dpop_nonce", StringComparison.Ordinal);
                    if (needsNonce && !nonceRetried) { nonceRetried = true; continue; }
                    if (!refreshed) { await RefreshAsync(session); refreshed = true; continue; }
                    Forget();
                    throw new SessionExpiredException();
                }
                throw new EUforiaException(Texts.ServerError(error ?? ((int)response.StatusCode).ToString()));
            }
        }
        finally { gate.Release(); }
    }

    private async Task RefreshAsync(Session session)
    {
        try
        {
            // Ohne Abbruch: Ein verbrauchtes, aber nicht gespeichertes Token würde abmelden.
            var next = await oauth.RefreshAsync(session);
            if (!ReferenceEquals(Session, session)) throw new SessionExpiredException();
            store.Save(next);
            Session = next;
        }
        catch (SessionExpiredException)
        {
            if (ReferenceEquals(Session, session)) Forget();
            throw;
        }
    }

    private void Forget()
    {
        store.Clear();
        Session = null;
        Changed?.Invoke();
    }
}
