using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace EUforia.Core;

public interface ISessionStore
{
    /// <summary>Die aktive Anmeldung.</summary>
    Session? Load();
    /// <summary>Speichert die Anmeldung und macht sie zur aktiven.</summary>
    void Save(Session session);
    /// <summary>Entfernt die aktive Anmeldung; danach ist keine aktiv.</summary>
    void Clear();
    /// <summary>Alle gespeicherten Anmeldungen, für den Kontowechsel.</summary>
    IReadOnlyList<Session> Saved => Load() is { } session ? [session] : [];
}

/// <summary>Mehrere Anmeldungen, je Konto (DID) eine, und welche gerade gilt.</summary>
public sealed record SessionList
{
    public List<Session> Sessions { get; init; } = [];
    public string? Active { get; init; }

    public Session? Current => Sessions.FirstOrDefault(s => s.Did == Active);

    /// <summary>Neu oder erneuert: ersetzt die Anmeldung desselben Kontos und macht sie aktiv.</summary>
    public SessionList With(Session session) =>
        new() { Sessions = [.. Sessions.Where(s => s.Did != session.Did), session], Active = session.Did };

    public SessionList Without(string did) =>
        new() { Sessions = [.. Sessions.Where(s => s.Did != did)], Active = Active == did ? null : Active };
}

/// <summary>Hält die Anmeldung und ruft damit den Server des Kontos auf.</summary>
public sealed class Account : IRecordWriter
{
    private readonly HttpClient http;
    private readonly ISessionStore store;
    private readonly OAuthClient oauth;
    private readonly SemaphoreSlim refreshing = new(1, 1);
    private readonly SemaphoreSlim writing = new(1, 1);
    private string? nonce;
    private (string Did, Profile Profile)? knownProfile;

    public Account(HttpClient http, ISessionStore store)
    {
        (this.http, this.store, oauth) = (http, store, new(http));
        var saved = store.Load();
        if (saved is not null && OAuthClient.Suffices(saved)) Session = saved;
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

    /// <summary>Alle gespeicherten Konten, das aktive eingeschlossen.</summary>
    public IReadOnlyList<Session> SavedSessions => store.Saved;

    /// <summary>Wechselt zu einem anderen gespeicherten Konto, ohne neue Anmeldung.</summary>
    public void SwitchTo(string did)
    {
        if (Session?.Did == did || store.Saved.FirstOrDefault(s => s.Did == did) is not { } target) return;
        store.Save(target);
        knownProfile = null;
        nonce = null;
        // Eine Anmeldung aus einer älteren Version reicht nicht für alle Funktionen: dann neu anmelden.
        if (OAuthClient.Suffices(target)) (Session, PreviousHandle) = (target, null);
        else (Session, PreviousHandle) = (null, target.Handle);
        Changed?.Invoke();
    }

    /// <summary>Meldet das aktive Konto ab; ist ein weiteres gespeichert, gilt danach dieses.</summary>
    public async Task SignOutAsync()
    {
        var old = Session;
        Forget();
        if (store.Saved.FirstOrDefault() is { } next) SwitchTo(next.Did);
        if (old is null) return;
        // Lokal ist man schon abgemeldet, der Widerruf beim Server ist ein Extra.
        try { await oauth.RevokeAsync(old); }
        catch (Exception e) when (e is HttpRequestException or EUforiaException or TaskCanceledException) { }
    }

    public Task<TimelinePage> GetTimelineAsync(string? cursor, CancellationToken ct = default) =>
        GetPostsAsync("app.bsky.feed.getTimeline?limit=50", cursor, ct);

    /// <summary>Beiträge eines Feeds. Manche Feeds richten sich nach den übergebenen Sprachen.</summary>
    public async Task<TimelinePage> GetFeedAsync(string uri, IReadOnlyList<string> languages, string? cursor, CancellationToken ct = default)
    {
        // Feeds laufen auf fremden Servern. Ist einer kurz weg, kommt oft schon beim nächsten Versuch eine Antwort.
        for (var attempt = 1; ; attempt++)
        {
            try { return await GetPostsAsync($"app.bsky.feed.getFeed?limit=50&feed={Uri.EscapeDataString(uri)}", cursor, ct, languages); }
            catch (ServerException e) when (e.Code is not ("RateLimitExceeded" or "429"))
            {
                if (attempt == 3) throw new EUforiaException(Texts.FeedUnavailable(e.Code));
                await Task.Delay(FeedRetryDelay * attempt, ct);
            }
        }
    }

    /// <summary>Ob die Anmeldung Rückmeldungen an Feeds erlaubt; Anmeldungen vor dieser Funktion tun das nicht.</summary>
    public bool CanRateFeeds => Session is { } session && OAuthClient.Allows(session, "app.bsky.feed.sendInteractions");

    /// <summary>Sagt dem Betreiber eines Feeds, dass er mehr oder weniger Beiträge wie diesen zeigen soll.</summary>
    /// <param name="service">Die DID des Betreibers; der eigene Server reicht den Aufruf dorthin weiter.</param>
    public async Task RateAsync(Post post, bool more, string service) =>
        (await SendAsync(HttpMethod.Post, "/xrpc/app.bsky.feed.sendInteractions", FeedRating.Body(post, more).ToJsonString(), CancellationToken.None,
            proxy: service + "#bsky_fg")).Dispose();

    public TimeSpan FeedRetryDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>Beliebte Feeds, mit Suchtext die passenden.</summary>
    public async Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct = default)
    {
        using var json = await GetAsync("/xrpc/app.bsky.unspecced.getPopularFeedGenerators?limit=30"
            + (query.Length == 0 ? "" : $"&query={Uri.EscapeDataString(query)}"), ct);
        return FeedParser.ParseFeeds(json.RootElement);
    }

    public Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct = default) =>
        GetPostsAsync($"app.bsky.feed.searchPosts?limit=50&q={Uri.EscapeDataString(query)}", cursor, ct);

    /// <summary>Ob die Anmeldung die Listen mit Followern erlaubt; Anmeldungen vor 1.2.0 tun das nicht.</summary>
    public bool CanListPeople => Session is { } session && OAuthClient.Allows(session, "app.bsky.graph.getFollowers");

    /// <summary>Wer dem Konto folgt oder wem es folgt, je Seite bis zu 100.</summary>
    public async Task<PeoplePage> GetPeopleAsync(string did, bool follows, string? cursor, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.graph.{(follows ? "getFollows" : "getFollowers")}?limit=100&actor={Uri.EscapeDataString(did)}"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return PeoplePage.Parse(json.RootElement, follows ? "follows" : "followers");
    }

    public async Task<PeoplePage> SearchPeopleAsync(string query, string? cursor, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.actor.searchActors?limit=50&q={Uri.EscapeDataString(query)}"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return PeoplePage.ParseSearch(json.RootElement);
    }

    /// <summary>Eigene Beiträge eines Kontos samt Antworten auf sich selbst und Weitergegebenem.</summary>
    public Task<TimelinePage> GetAuthorPostsAsync(string did, string? cursor, CancellationToken ct = default) =>
        GetPostsAsync($"app.bsky.feed.getAuthorFeed?limit=50&filter=posts_and_author_threads&includePins=true&actor={Uri.EscapeDataString(did)}", cursor, ct);

    /// <summary>Beiträge für einen Tab im Profil.</summary>
    public async Task<TimelinePage> GetProfilePostsAsync(string did, ProfileTab tab, string? cursor, CancellationToken ct = default)
    {
        if (tab == ProfileTab.Posts) return await GetAuthorPostsAsync(did, cursor, ct);
        if (tab == ProfileTab.Likes) return await GetLikedPostsAsync(did, cursor, ct);
        var page = await GetPostsAsync($"app.bsky.feed.getAuthorFeed?limit=50&filter={tab.Filter()}&actor={Uri.EscapeDataString(did)}", cursor, ct);
        return tab == ProfileTab.Replies ? page.OnlyReplies() : page;
    }

    // Aus den eigenen Einträgen gelesen, dafür braucht die Anmeldung kein weiteres Recht.
    private async Task<TimelinePage> GetLikedPostsAsync(string did, string? cursor, CancellationToken ct)
    {
        using var json = await GetAsync($"/xrpc/com.atproto.repo.listRecords?repo={Uri.EscapeDataString(did)}&collection=app.bsky.feed.like&limit=50"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        var (uris, next) = FeedParser.ParseLikes(json.RootElement);
        return FeedParser.InOrder(await GetPostsAsync(uris, ct), uris, next);
    }

    public async Task<PostThread> GetThreadAsync(string uri, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.feed.getPostThread?depth=10&parentHeight=20&uri={Uri.EscapeDataString(uri)}", ct);
        return FeedParser.ParseThread(json.RootElement);
    }

    public async Task<PostRef> CreateAsync(string collection, JsonObject record, string? rkey = null)
    {
        record["$type"] = collection;
        record["createdAt"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
        using var json = await PostAsync("com.atproto.repo.createRecord", rkey is null
            ? new() { ["collection"] = collection, ["record"] = record.DeepClone() }
            : new() { ["collection"] = collection, ["rkey"] = rkey, ["record"] = record.DeepClone() });
        return new(json.RootElement.GetProperty("uri").GetString()!, json.RootElement.GetProperty("cid").GetString()!);
    }

    public async Task<JsonObject> UploadBlobAsync(byte[] data, string mimeType, CancellationToken ct = default)
    {
        using var json = await SendAsync(HttpMethod.Post, "/xrpc/com.atproto.repo.uploadBlob", null, ct, upload: (data, mimeType));
        return JsonNode.Parse(json.RootElement.GetProperty("blob").GetRawText())!.AsObject();
    }

    public Task<JsonObject> UploadVideoAsync(Func<Stream> open, string mimeType, IProgress<PublishStep>? progress, CancellationToken ct = default)
    {
        var session = Session ?? throw new SessionExpiredException();
        return VideoService.UploadAsync(http, ServiceAuthAsync, session.Did, session.Pds.Host, open, mimeType, progress, ct);
    }

    /// <summary>Kurzlebige Zugangsmarke, mit der ein anderer Dienst einen einzelnen Aufruf in unserem Namen machen darf.</summary>
    private async Task<string> ServiceAuthAsync(string audience, string method)
    {
        var expires = DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds();
        using var json = await GetAsync($"/xrpc/com.atproto.server.getServiceAuth?aud={Uri.EscapeDataString(audience)}&lxm={method}&exp={expires}", CancellationToken.None);
        return json.RootElement.GetProperty("token").GetString()!;
    }

    public async Task DeleteAsync(string uri)
    {
        // at://DID/Sammlung/Schlüssel
        var parts = uri.Split('/');
        (await PostAsync("com.atproto.repo.deleteRecord", new() { ["collection"] = parts[3], ["rkey"] = parts[4] })).Dispose();
    }

    public async Task MuteAsync(string did, bool mute) =>
        (await SendAsync(HttpMethod.Post, mute ? "/xrpc/app.bsky.graph.muteActor" : "/xrpc/app.bsky.graph.unmuteActor",
            new JsonObject { ["actor"] = did }.ToJsonString(), CancellationToken.None)).Dispose();

    public async Task PinAsync(PostRef? post)
    {
        const string collection = "app.bsky.actor.profile";
        var did = Session?.Did ?? throw new SessionExpiredException();
        using var json = await GetAsync($"/xrpc/com.atproto.repo.getRecord?repo={Uri.EscapeDataString(did)}&collection={collection}&rkey=self", CancellationToken.None);
        // Alle anderen Angaben bleiben unverändert, auch solche, die EUforia nicht kennt.
        var profile = JsonNode.Parse(json.RootElement.GetProperty("value").GetRawText())!.AsObject();
        if (post is null) profile.Remove("pinnedPost");
        else profile["pinnedPost"] = new JsonObject { ["uri"] = post.Uri, ["cid"] = post.Cid };
        // swapRecord: Hat eine andere App das Profil inzwischen geändert, lehnt der Server ab, statt es zu überschreiben.
        (await PostAsync("com.atproto.repo.putRecord", new()
        {
            ["collection"] = collection, ["rkey"] = "self", ["record"] = profile, ["swapRecord"] = json.RootElement.GetProperty("cid").GetString(),
        })).Dispose();
    }

    /// <summary>
    /// Ändert Name, Beschreibung und Pronomen des eigenen Profils, auf Wunsch auch Bild und Banner (neues Bild oder
    /// entfernen). Alles andere im Profil bleibt, wie es ist, auch Angaben, die EUforia nicht kennt.
    /// </summary>
    public async Task UpdateProfileAsync(ProfileEdit edit)
    {
        const string collection = "app.bsky.actor.profile";
        var did = Session?.Did ?? throw new SessionExpiredException();
        JsonObject profile;
        string? cid;
        try
        {
            using var json = await GetAsync($"/xrpc/com.atproto.repo.getRecord?repo={Uri.EscapeDataString(did)}&collection={collection}&rkey=self", CancellationToken.None);
            profile = JsonNode.Parse(json.RootElement.GetProperty("value").GetRawText())!.AsObject();
            cid = json.RootElement.GetProperty("cid").GetString();
        }
        // Wer nie ein Profil angelegt hat, bekommt eines; jeder andere Fehler bricht ab, damit nichts überschrieben wird.
        catch (EUforiaException e) when (e.Message.Contains("RecordNotFound", StringComparison.Ordinal))
        {
            profile = new JsonObject { ["$type"] = collection };
            cid = null;
        }
        void Set(string key, string value)
        {
            if (value.Trim().Length == 0) profile.Remove(key); else profile[key] = value.Trim();
        }
        Set("displayName", edit.Name);
        Set("description", edit.Description);
        Set("pronouns", edit.Pronouns);
        foreach (var (key, image) in new[] { ("avatar", edit.Avatar), ("banner", edit.Banner) })
        {
            if (image is ImageChange.Remove) profile.Remove(key);
            else if (image is ImageChange.Replace { Data: var data, MimeType: var mime }) profile[key] = await UploadBlobAsync(data, mime);
        }

        // Links sind eigene Einträge (app.bsky.actor.link); das Profil nennt sie in der gezeigten Reihenfolge.
        var dropped = new List<string>();
        if (edit.Links is { } links)
        {
            var old = await GetOwnLinksAsync();
            var refs = new JsonArray();
            foreach (var link in links.Take(ProfileLinks.Max))
            {
                var url = ProfileLinks.Normalize(link.Url) ?? throw new EUforiaException(Texts.LinkInvalid(link.Url));
                var title = link.Title.Trim();
                var before = old.FirstOrDefault(o => o.Uri is not null && o.Uri == link.Uri);
                PostRef saved;
                if (before is { Uri: { } uri, Cid: { } same } && before.Url == url && before.Title == title) saved = new(uri, same);
                else
                {
                    var record = new JsonObject { ["$type"] = "app.bsky.actor.link", ["url"] = url };
                    if (title.Length > 0) record["title"] = title;
                    // Das Symbol der Seite bleibt, solange die Adresse gleich ist.
                    if (before is { Icon: { } icon } && before.Url == url) record["icon"] = icon.DeepClone();
                    if (before?.Uri is { } existing)
                    {
                        record["createdAt"] = before.CreatedAt ?? DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
                        using var put = await PostAsync("com.atproto.repo.putRecord", new()
                        {
                            ["collection"] = "app.bsky.actor.link", ["rkey"] = existing.Split('/')[^1], ["record"] = record,
                        });
                        saved = new(put.RootElement.GetProperty("uri").GetString()!, put.RootElement.GetProperty("cid").GetString()!);
                    }
                    else saved = await CreateAsync("app.bsky.actor.link", record);
                }
                refs.Add(new JsonObject { ["uri"] = saved.Uri, ["cid"] = saved.Cid });
            }
            if (refs.Count == 0) profile.Remove("links"); else profile["links"] = refs;
            profile.Remove("website");
            var kept = refs.Select(r => (string?)r!["uri"]).ToHashSet();
            dropped.AddRange(old.Where(o => o.Uri is not null && !kept.Contains(o.Uri)).Select(o => o.Uri!));
        }

        var request = new JsonObject { ["collection"] = collection, ["rkey"] = "self", ["record"] = profile };
        // swapRecord: Hat eine andere App das Profil inzwischen geändert, lehnt der Server ab, statt es zu überschreiben.
        if (cid is not null) request["swapRecord"] = cid;
        (await PostAsync("com.atproto.repo.putRecord", request)).Dispose();
        knownProfile = null;
        // Erst löschen, wenn das Profil nicht mehr auf sie zeigt.
        foreach (var uri in dropped)
        {
            try { await DeleteAsync(uri); }
            catch (EUforiaException) { }
        }
    }

    /// <summary>Legt einen Beitrag unter "Gespeichert" ab oder nimmt ihn heraus. Das sieht nur man selbst.</summary>
    public async Task BookmarkAsync(string uri, string cid, bool save)
    {
        // Ohne "repo": Lesezeichen verwaltet die AppView, nicht das eigene Repository.
        var body = save ? new JsonObject { ["uri"] = uri, ["cid"] = cid } : new JsonObject { ["uri"] = uri };
        (await SendAsync(HttpMethod.Post, "/xrpc/app.bsky.bookmark." + (save ? "createBookmark" : "deleteBookmark"), body.ToJsonString(), CancellationToken.None)).Dispose();
    }

    public async Task<TimelinePage> GetBookmarksAsync(string? cursor, CancellationToken ct = default)
    {
        using var json = await GetAsync("/xrpc/app.bsky.bookmark.getBookmarks?limit=50" + (cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor)), ct);
        return FeedParser.ParseBookmarks(json.RootElement);
    }

    /// <summary>Die eigenen Profil-Links direkt aus dem Repository, in der Reihenfolge des Profils.</summary>
    public async Task<IReadOnlyList<LinkEdit>> GetOwnLinksAsync()
    {
        var did = Session?.Did ?? throw new SessionExpiredException();
        List<string> order;
        try
        {
            using var profile = await GetAsync($"/xrpc/com.atproto.repo.getRecord?repo={Uri.EscapeDataString(did)}&collection=app.bsky.actor.profile&rkey=self", CancellationToken.None);
            order = profile.RootElement.GetProperty("value").TryGetProperty("links", out var refs) && refs.ValueKind == JsonValueKind.Array
                ? [.. refs.EnumerateArray().Select(r => r.TryGetProperty("uri", out var u) ? u.GetString() ?? "" : "")]
                : [];
            if (order.Count == 0 && profile.RootElement.GetProperty("value").TryGetProperty("website", out var site) && site.GetString() is { } website)
                return [new LinkEdit(website, "")];
        }
        catch (EUforiaException e) when (e.Message.Contains("RecordNotFound", StringComparison.Ordinal)) { return []; }
        if (order.Count == 0) return [];
        using var list = await GetAsync($"/xrpc/com.atproto.repo.listRecords?repo={Uri.EscapeDataString(did)}&collection=app.bsky.actor.link&limit=100", CancellationToken.None);
        var records = list.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r => r.GetProperty("uri").GetString() ?? "", r => r);
        var result = new List<LinkEdit>();
        foreach (var uri in order)
        {
            if (!records.TryGetValue(uri, out var r)) continue;
            var value = r.GetProperty("value");
            string? Text(string key) => value.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            result.Add(new LinkEdit(Text("url") ?? "", Text("title") ?? "")
            {
                Uri = uri, Cid = r.GetProperty("cid").GetString(), CreatedAt = Text("createdAt"),
                Icon = value.TryGetProperty("icon", out var icon) ? JsonNode.Parse(icon.GetRawText()) as JsonObject : null,
            });
        }
        return result;
    }

    /// <summary>Benachrichtigungen, neueste zuerst; mit mentionsOnly nur Antworten, Erwähnungen und Zitate.</summary>
    public async Task<NotificationPage> GetNotificationsAsync(string? cursor, bool mentionsOnly, CancellationToken ct = default)
    {
        using var json = await GetAsync("/xrpc/app.bsky.notification.listNotifications?limit=50"
            + (mentionsOnly ? "&reasons=reply&reasons=mention&reasons=quote" : "")
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return NotificationParser.Parse(json.RootElement);
    }

    /// <summary>
    /// Ändert den Text eines eigenen Beitrags. Bluesky nimmt das nur einmal an, in den ersten fünf Minuten
    /// und nur für Text, Links und Sprache; alles andere im Beitrag bleibt, wie es ist.
    /// Liefert den Beitrag so, wie ihn der Server danach zeigt.
    /// </summary>
    public async Task<Post> EditPostAsync(Post post, string text, Func<string, Task<string?>>? resolve)
    {
        var parts = post.AtUri.Split('/');
        using var current = await GetAsync($"/xrpc/com.atproto.repo.getRecord?repo={Uri.EscapeDataString(parts[2])}&collection=app.bsky.feed.post&rkey={parts[4]}", CancellationToken.None);
        // Wurde der Beitrag inzwischen anderswo geändert, nichts überschreiben.
        if (current.RootElement.GetProperty("cid").GetString() != post.Cid) throw new EUforiaException(Texts.PostChangedMeanwhile);
        var record = JsonNode.Parse(current.RootElement.GetProperty("value").GetRawText())!.AsObject();
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        record["text"] = text;
        if (await Facets.DetectAsync(text, resolve) is { Count: > 0 } facets) record["facets"] = facets;
        else record.Remove("facets");
        using var put = await PostAsync("com.atproto.repo.putRecord", new()
        {
            ["collection"] = "app.bsky.feed.post", ["rkey"] = parts[4], ["record"] = record, ["swapRecord"] = post.Cid,
        });
        var cid = put.RootElement.GetProperty("cid").GetString();
        // Der eigene Server nimmt jede Änderung an; erst wenn Bluesky sie zeigt, hat es geklappt.
        for (var i = 0; i < 15; i++)
        {
            await Task.Delay(1000);
            if ((await GetPostsAsync([post.AtUri])).FirstOrDefault() is { } shown && shown.Cid == cid) return shown;
        }
        throw new EUforiaException(Texts.EditNotConfirmed);
    }

    /// <summary>Beiträge zu at://-Adressen, höchstens 25 auf einmal.</summary>
    public async Task<List<Post>> GetPostsAsync(IEnumerable<string> uris, CancellationToken ct = default)
    {
        var posts = new List<Post>();
        foreach (var chunk in uris.Chunk(25))
        {
            using var json = await GetAsync("/xrpc/app.bsky.feed.getPosts?" + string.Join("&", chunk.Select(u => $"uris={Uri.EscapeDataString(u)}")), ct);
            posts.AddRange(NotificationParser.ParsePosts(json.RootElement));
        }
        return posts;
    }

    public async Task<int> GetUnreadCountAsync(CancellationToken ct = default)
    {
        using var json = await GetAsync("/xrpc/app.bsky.notification.getUnreadCount", ct);
        return json.RootElement.TryGetProperty("count", out var count) && count.TryGetInt32(out var n) ? n : 0;
    }

    /// <summary>Markiert alle Benachrichtigungen bis jetzt als gelesen.</summary>
    public async Task UpdateSeenAsync(DateTimeOffset seenAt) =>
        (await SendAsync(HttpMethod.Post, "/xrpc/app.bsky.notification.updateSeen",
            new JsonObject { ["seenAt"] = seenAt.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture) }.ToJsonString(),
            CancellationToken.None)).Dispose();

    /// <summary>Benachrichtigungen über neue Beiträge eines Kontos ein- oder ausschalten.</summary>
    public async Task SetActivitySubscriptionAsync(string did, ActivitySubscription subscription) =>
        (await SendAsync(HttpMethod.Post, "/xrpc/app.bsky.notification.putActivitySubscription", new JsonObject
        {
            ["subject"] = did,
            ["activitySubscription"] = new JsonObject
            {
                ["post"] = subscription != ActivitySubscription.None,
                ["reply"] = subscription == ActivitySubscription.PostsAndReplies,
            },
        }.ToJsonString(), CancellationToken.None)).Dispose();

    /// <summary>Die eigenen Listen von Konten.</summary>
    /// <summary>Alle Einstellungen des Kontos, wie sie der Server speichert. Der PDS beantwortet das selbst.</summary>
    public async Task<JsonDocument> GetPreferencesAsync(CancellationToken ct = default) =>
        await GetAsync("/xrpc/app.bsky.actor.getPreferences", ct);

    public async Task PutPreferencesAsync(JsonArray preferences) =>
        (await SendAsync(HttpMethod.Post, "/xrpc/app.bsky.actor.putPreferences",
            new JsonObject { ["preferences"] = preferences }.ToJsonString(), CancellationToken.None)).Dispose();

    /// <summary>Stummgeschaltete oder blockierte Konten, je Seite bis zu 100.</summary>
    public async Task<(List<Profile> Profiles, string? Cursor)> GetModeratedAccountsAsync(bool blocked, string? cursor, CancellationToken ct = default)
    {
        var call = blocked ? "app.bsky.graph.getBlocks" : "app.bsky.graph.getMutes";
        using var json = await GetAsync($"/xrpc/{call}?limit=100" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        var list = FeedParser.Items(json.RootElement, blocked ? "blocks" : "mutes").Select(FeedParser.ParseProfile).ToList();
        return (list, FeedParser.Str(json.RootElement, "cursor"));
    }

    /// <summary>Eigene Listen, jeweils mit dem Eintrag des Kontos, falls es darin steht.</summary>
    public async Task<List<ListMembership>> GetListsWithMembershipAsync(string did, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.graph.getListsWithMembership?limit=100&actor={Uri.EscapeDataString(did)}", ct);
        return ListParser.ParseMemberships(json.RootElement);
    }

    /// <summary>Die Konten einer Liste, etwa eines Startpakets.</summary>
    public async Task<PeoplePage> GetListPeopleAsync(string list, string? cursor, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/app.bsky.graph.getList?limit=100&list={Uri.EscapeDataString(list)}"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return PeoplePage.ParseList(json.RootElement);
    }

    /// <summary>Abonnierte Moderationslisten: blockierte oder stummgeschaltete.</summary>
    public async Task<List<ModerationList>> GetSubscribedListsAsync(bool blocked, CancellationToken ct = default)
    {
        using var json = await GetAsync($"/xrpc/{(blocked ? "app.bsky.graph.getListBlocks" : "app.bsky.graph.getListMutes")}?limit=100", ct);
        return ListParser.ParseSubscribed(json.RootElement);
    }

    public async Task MuteListAsync(string list, bool mute) =>
        (await SendAsync(HttpMethod.Post, mute ? "/xrpc/app.bsky.graph.muteActorList" : "/xrpc/app.bsky.graph.unmuteActorList",
            new JsonObject { ["list"] = list }.ToJsonString(), CancellationToken.None)).Dispose();

    /// <summary>Meldung an die Moderation von Bluesky. subject: ein Konto (repoRef) oder ein Beitrag (strongRef).</summary>
    public async Task ReportAsync(JsonObject subject, ReportReason reason, string details) =>
        (await SendAsync(HttpMethod.Post, "/xrpc/com.atproto.moderation.createReport", new JsonObject
        {
            ["reasonType"] = ListParser.ReasonType(reason), ["reason"] = details.Trim(), ["subject"] = subject,
        }.ToJsonString(), CancellationToken.None, proxy: ModerationService)).Dispose();

    /// <summary>Der Moderationsdienst von Bluesky; Meldungen leitet der PDS dorthin weiter.</summary>
    private const string ModerationService = "did:plc:ar7c4by46qjdydhdevvrndac#atproto_labeler";

    // Direktnachrichten laufen über den Chat-Dienst von Bluesky; der Server des Kontos leitet weiter.
    private const string ChatService = "did:web:api.bsky.chat#bsky_chat";

    private async Task<JsonDocument> ChatGetAsync(string query, CancellationToken ct) =>
        await SendAsync(HttpMethod.Get, "/xrpc/chat.bsky.convo." + query, null, ct, proxy: ChatService);

    private async Task<JsonDocument> ChatPostAsync(string method, JsonObject body) =>
        await SendAsync(HttpMethod.Post, "/xrpc/chat.bsky.convo." + method, body.ToJsonString(), CancellationToken.None, proxy: ChatService);

    /// <summary>Chats, zuletzt aktive zuerst; mit requests nur die noch nicht angenommenen Anfragen.</summary>
    public async Task<(List<Conversation> Items, string? Cursor)> GetConversationsAsync(bool requests, string? cursor, CancellationToken ct = default)
    {
        using var json = await ChatGetAsync($"listConvos?limit=50&status={(requests ? "request" : "accepted")}"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return ChatParser.ParseConversations(json.RootElement);
    }

    /// <summary>Ungelesene Nachrichten aller Chats, für die Zahl im Menü.</summary>
    public async Task<int> GetUnreadMessagesAsync(CancellationToken ct = default)
    {
        using var json = await ChatGetAsync("listConvos?limit=100&readState=unread", ct);
        return ChatParser.UnreadCount(ChatParser.ParseConversations(json.RootElement).Items);
    }

    public async Task<Conversation> GetConversationAsync(string id, CancellationToken ct = default)
    {
        using var json = await ChatGetAsync($"getConvo?convoId={Uri.EscapeDataString(id)}", ct);
        return ChatParser.ParseConversation(json.RootElement.GetProperty("convo"));
    }

    /// <summary>Der Chat mit einer Person; der Dienst legt ihn an, falls es noch keinen gibt.</summary>
    public async Task<Conversation> GetConversationWithAsync(string did, CancellationToken ct = default)
    {
        using var json = await ChatGetAsync($"getConvoForMembers?members={Uri.EscapeDataString(did)}", ct);
        return ChatParser.ParseConversation(json.RootElement.GetProperty("convo"));
    }

    /// <summary>Ob man dieser Person schreiben darf; das legt sie selbst in ihren Einstellungen fest.</summary>
    public async Task<bool> CanMessageAsync(string did, CancellationToken ct = default)
    {
        using var json = await ChatGetAsync($"getConvoAvailability?members={Uri.EscapeDataString(did)}", ct);
        return json.RootElement.TryGetProperty("canChat", out var can) && can.ValueKind == JsonValueKind.True;
    }

    /// <summary>Nachrichten, neueste zuerst.</summary>
    public async Task<(List<ChatMessage> Items, string? Cursor)> GetMessagesAsync(string id, string? cursor, CancellationToken ct = default)
    {
        using var json = await ChatGetAsync($"getMessages?limit=50&convoId={Uri.EscapeDataString(id)}"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct);
        return ChatParser.ParseMessages(json.RootElement);
    }

    public async Task<ChatMessage?> SendMessageAsync(string id, string text)
    {
        var message = new JsonObject { ["text"] = text };
        // Links und Hashtags anklickbar; Erwähnungen braucht ein Chat nicht.
        if (await Facets.DetectAsync(text, null) is { Count: > 0 } facets) message["facets"] = facets;
        using var json = await ChatPostAsync("sendMessage", new() { ["convoId"] = id, ["message"] = message });
        return ChatParser.ParseMessage(json.RootElement);
    }

    public async Task MarkReadAsync(string id) => (await ChatPostAsync("updateRead", new() { ["convoId"] = id })).Dispose();

    public async Task AcceptAsync(string id) => (await ChatPostAsync("acceptConvo", new() { ["convoId"] = id })).Dispose();

    public async Task LeaveAsync(string id) => (await ChatPostAsync("leaveConvo", new() { ["convoId"] = id })).Dispose();

    public async Task MuteConversationAsync(string id, bool mute) =>
        (await ChatPostAsync(mute ? "muteConvo" : "unmuteConvo", new() { ["convoId"] = id })).Dispose();

    /// <summary>Löscht eine Nachricht nur für sich selbst; die anderen sehen sie weiter.</summary>
    public async Task DeleteMessageAsync(string id, string messageId) =>
        (await ChatPostAsync("deleteMessageForSelf", new() { ["convoId"] = id, ["messageId"] = messageId })).Dispose();

    public async Task<List<UserList>> GetOwnListsAsync(CancellationToken ct = default)
    {
        var did = Session?.Did ?? throw new SessionExpiredException();
        using var json = await GetAsync($"/xrpc/app.bsky.graph.getLists?limit=100&actor={Uri.EscapeDataString(did)}", ct);
        return InteractionSettings.ParseLists(json.RootElement);
    }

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

    private Task<JsonDocument> GetAsync(string path, CancellationToken ct, IReadOnlyList<string>? languages = null) =>
        SendAsync(HttpMethod.Get, path, null, ct, languages);

    private Task<JsonDocument> PostAsync(string method, JsonObject body)
    {
        body["repo"] = Session?.Did ?? throw new SessionExpiredException();
        return SendAsync(HttpMethod.Post, $"/xrpc/{method}", body.ToJsonString(), CancellationToken.None);
    }

    private async Task<JsonDocument> SendAsync(HttpMethod method, string path, string? content, CancellationToken ct, IReadOnlyList<string>? languages = null,
        (byte[] Data, string MimeType)? upload = null, string? proxy = null)
    {
        // Lesen darf gleichzeitig laufen, Geschriebenes bleibt in der Reihenfolge.
        var write = method != HttpMethod.Get;
        if (write) await writing.WaitAsync(ct);
        try
        {
            var did = Session?.Did;
            var refreshed = false;
            var nonceRetried = false;
            while (true)
            {
                var session = Session ?? throw new SessionExpiredException();
                // Inzwischen das Konto gewechselt: Die Antwort will niemand mehr, und Geschriebenes gehört nicht ins andere Konto.
                if (session.Did != did) throw new OperationCanceledException();
                if (session.ExpiresAt < DateTimeOffset.UtcNow.AddSeconds(30) && !refreshed)
                {
                    await RefreshOnceAsync(session);
                    refreshed = true;
                    continue;
                }

                var uri = new Uri(session.Pds, path);
                using var key = new DpopKey(session.DpopKey);
                using var request = new HttpRequestMessage(method, uri);
                if (content is not null) request.Content = new StringContent(content, Encoding.UTF8, "application/json");
                if (upload is { } file)
                {
                    request.Content = new ByteArrayContent(file.Data);
                    request.Content.Headers.ContentType = new(file.MimeType);
                }
                request.Headers.TryAddWithoutValidation("Authorization", $"DPoP {session.AccessToken}");
                request.Headers.Add("DPoP", key.CreateProof(method, uri, nonce, session.AccessToken));
                if (languages is { Count: > 0 }) request.Headers.TryAddWithoutValidation("Accept-Language", string.Join(',', languages));
                if (proxy is not null) request.Headers.TryAddWithoutValidation("atproto-proxy", proxy);
                using var response = await http.SendAsync(request, ct);
                if (response.Headers.TryGetValues("DPoP-Nonce", out var values)) nonce = values.First();

                var body = await response.Content.ReadAsStringAsync(ct);
                if (response.IsSuccessStatusCode) return JsonDocument.Parse(body.Length == 0 ? "{}" : body);

                var error = OAuthClient.ErrorCode(body);
                // Fehlt nur ein Recht, bleibt die Anmeldung gültig; abmelden würde nichts bessern.
                if (error is "ScopeMissingError" or "InsufficientScope" or "insufficient_scope")
                    throw new EUforiaException(Texts.ScopeMissing);
                if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    var needsNonce = error == "use_dpop_nonce"
                        || response.Headers.WwwAuthenticate.ToString().Contains("use_dpop_nonce", StringComparison.Ordinal);
                    if (needsNonce && !nonceRetried) { nonceRetried = true; continue; }
                    if (!refreshed) { await RefreshOnceAsync(session); refreshed = true; continue; }
                    if (ReferenceEquals(Session, session)) Forget();
                    throw new SessionExpiredException();
                }
                throw new ServerException(error ?? ((int)response.StatusCode).ToString());
            }
        }
        finally { if (write) writing.Release(); }
    }

    // Refresh-Tokens gelten nur einmal: Brauchen mehrere Aufrufe zugleich ein neues, holt es nur der erste.
    private async Task RefreshOnceAsync(Session session)
    {
        await refreshing.WaitAsync();
        try { if (ReferenceEquals(Session, session)) await RefreshAsync(session); }
        finally { refreshing.Release(); }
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
