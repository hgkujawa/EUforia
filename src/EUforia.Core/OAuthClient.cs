using System.Text.Json;

namespace EUforia.Core;

public sealed record Session
{
    public required string Did { get; init; }
    public required string Handle { get; init; }
    /// <summary>Umfang der Zustimmung. Passt er nicht mehr zur App, ist eine neue Anmeldung nötig.</summary>
    public string? Scope { get; init; }
    public required Uri Pds { get; init; }
    public required Uri TokenEndpoint { get; init; }
    public Uri? RevocationEndpoint { get; init; }
    public required string DpopKey { get; init; }
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}

/// <summary>Wartet auf die Rückkehr aus dem Browser.</summary>
public interface ICallbackListener : IDisposable
{
    Uri RedirectUri { get; }
    Task<IReadOnlyDictionary<string, string>> WaitAsync(CancellationToken ct);
}

/// <summary>OAuth-Anmeldung nach https://atproto.com/specs/oauth (öffentlicher nativer Client).</summary>
public sealed class OAuthClient(HttpClient http)
{
    // Nur lesen: Timeline, Suche und Profil. Für neue Funktionen hier erweitern, danach ist eine neue Anmeldung nötig.
    // getFeedSkeleton verlangt der Server zusätzlich, weil er damit in unserem Namen den Betreiber des Feeds fragt.
    public const string Scope = "atproto "
        + "repo?collection=app.bsky.feed.like&collection=app.bsky.feed.repost&collection=app.bsky.feed.post&collection=app.bsky.feed.threadgate&collection=app.bsky.feed.postgate&collection=app.bsky.graph.follow&collection=app.bsky.graph.block&collection=app.bsky.graph.listitem&collection=app.bsky.graph.listblock&action=create&action=delete "
        + "repo:app.bsky.actor.profile?action=create&action=update repo:app.bsky.actor.link repo:app.bsky.feed.post?action=update "
        // Bilder und Videos für eigene Beiträge.
        + "blob?accept=image/*&accept=video/* "
        // uploadBlob und getUploadLimits für Zugangsmarken des Videodienstes; chat.bsky.* für Direktnachrichten.
        + "rpc?lxm=com.atproto.repo.uploadBlob&lxm=app.bsky.video.getUploadLimits&lxm=app.bsky.feed.getTimeline&lxm=app.bsky.feed.getPostThread&lxm=app.bsky.graph.muteActor&lxm=app.bsky.graph.unmuteActor&lxm=app.bsky.feed.getFeed&lxm=app.bsky.feed.getFeedSkeleton&lxm=app.bsky.unspecced.getPopularFeedGenerators&lxm=app.bsky.feed.searchPosts&lxm=app.bsky.feed.getAuthorFeed&lxm=app.bsky.actor.getProfile&lxm=app.bsky.graph.getFollowers&lxm=app.bsky.graph.getFollows&lxm=app.bsky.actor.searchActors&lxm=app.bsky.graph.getLists&lxm=app.bsky.feed.getPosts&lxm=app.bsky.notification.listNotifications&lxm=app.bsky.notification.getUnreadCount&lxm=app.bsky.notification.updateSeen&lxm=app.bsky.notification.putActivitySubscription&lxm=app.bsky.actor.getPreferences&lxm=app.bsky.actor.putPreferences&lxm=app.bsky.graph.getMutes&lxm=app.bsky.graph.getBlocks&lxm=app.bsky.graph.getListMutes&lxm=app.bsky.graph.getListBlocks&lxm=app.bsky.graph.muteActorList&lxm=app.bsky.graph.unmuteActorList&lxm=app.bsky.graph.getList&lxm=app.bsky.graph.getListsWithMembership&lxm=com.atproto.moderation.createReport&lxm=app.bsky.labeler.getServices&lxm=app.bsky.bookmark.createBookmark&lxm=app.bsky.bookmark.deleteBookmark&lxm=app.bsky.bookmark.getBookmarks&lxm=chat.bsky.convo.listConvos&lxm=chat.bsky.convo.getConvo&lxm=chat.bsky.convo.getConvoForMembers&lxm=chat.bsky.convo.getConvoAvailability&lxm=chat.bsky.convo.getMessages&lxm=chat.bsky.convo.sendMessage&lxm=chat.bsky.convo.updateRead&lxm=chat.bsky.convo.updateAllRead&lxm=chat.bsky.convo.acceptConvo&lxm=chat.bsky.convo.leaveConvo&lxm=chat.bsky.convo.muteConvo&lxm=chat.bsky.convo.unmuteConvo&lxm=chat.bsky.convo.deleteMessageForSelf&lxm=chat.bsky.convo.getLog&aud=* "
        // Rückmeldung an den Betreiber eines Feeds: mehr oder weniger davon.
        + "rpc:app.bsky.feed.sendInteractions?aud=*";

    /// <summary>
    /// Veröffentlichte Beschreibung der App (web/euforia-client-metadata.json, auf rentenbaer.de). Ihr scope muss
    /// jeden Teil von Scope wörtlich enthalten, und dazu die Teile aller Versionen, die noch benutzt werden; sonst können die sich
    /// nicht mehr anmelden (invalid_scope). Ein Test prüft das. Neue Teile also anhängen, alte stehen lassen, und die Datei neu hochladen.
    /// </summary>
    public const string PublicClientId = "https://rentenbaer.de/euforia-client-metadata.json";

    // Entwicklungs-Client ohne veröffentlichte Metadaten, für Debug-Builds: neue Rechte lassen sich so ohne Hochladen ausprobieren.
    public static readonly string DevelopmentClientId =
        $"http://localhost?redirect_uri={Uri.EscapeDataString("http://127.0.0.1/callback")}&scope={Uri.EscapeDataString(Scope)}";

#if DEBUG
    public static readonly string ClientId = DevelopmentClientId;
#else
    public static readonly string ClientId = PublicClientId;
#endif

    private readonly Dictionary<string, string> nonces = [];

    public async Task<Session> SignInAsync(string handle, ICallbackListener listener, Func<Uri, Task> openBrowser, CancellationToken ct = default)
    {
        var identity = await new IdentityResolver(http).ResolveAsync(handle, ct);
        var server = await DiscoverAsync(identity.Pds, ct);
        using var key = new DpopKey();
        var verifier = Core.DpopKey.RandomToken();
        var state = Core.DpopKey.RandomToken();

        using var par = await PostAsync(server.ParEndpoint, key, new()
        {
            ["client_id"] = ClientId,
            ["redirect_uri"] = listener.RedirectUri.ToString(),
            ["scope"] = Scope,
            ["response_type"] = "code",
            ["code_challenge"] = Core.DpopKey.Sha256(verifier),
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["login_hint"] = identity.Handle,
        }, ct);
        var requestUri = par.RootElement.GetProperty("request_uri").GetString()!;

        await openBrowser(new($"{server.AuthorizationEndpoint}?client_id={Uri.EscapeDataString(ClientId)}&request_uri={Uri.EscapeDataString(requestUri)}"));
        var answer = await listener.WaitAsync(ct);

        if (answer.GetValueOrDefault("state") != state || answer.GetValueOrDefault("iss") != server.Issuer)
            throw new EUforiaException(Texts.SignInMismatch);
        if (answer.TryGetValue("error", out var error))
            throw new EUforiaException(error == "access_denied"
                ? Texts.SignInCancelled
                : Texts.SignInRefused(error));
        if (!answer.TryGetValue("code", out var code))
            throw new EUforiaException(Texts.SignInNoCode);

        using var token = await PostAsync(server.TokenEndpoint, key, new()
        {
            ["client_id"] = ClientId,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = listener.RedirectUri.ToString(),
            ["code_verifier"] = verifier,
        }, ct);
        EnsureAccount(token.RootElement, identity.Did, Scope);

        return new()
        {
            Did = identity.Did,
            Handle = identity.Handle,
            Scope = Scope,
            Pds = identity.Pds,
            TokenEndpoint = server.TokenEndpoint,
            RevocationEndpoint = server.RevocationEndpoint,
            DpopKey = key.Export(),
            AccessToken = token.RootElement.GetProperty("access_token").GetString()!,
            RefreshToken = token.RootElement.GetProperty("refresh_token").GetString()!,
            ExpiresAt = Expiry(token.RootElement),
        };
    }

    public async Task<Session> RefreshAsync(Session session, CancellationToken ct = default)
    {
        using var key = new DpopKey(session.DpopKey);
        using var token = await PostAsync(session.TokenEndpoint, key, new()
        {
            ["client_id"] = ClientId,
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = session.RefreshToken,
        }, ct);
        // Eine ältere Anmeldung hat nur die Rechte von damals.
        EnsureAccount(token.RootElement, session.Did, session.Scope ?? Scope);
        return session with
        {
            AccessToken = token.RootElement.GetProperty("access_token").GetString()!,
            RefreshToken = token.RootElement.TryGetProperty("refresh_token", out var next) ? next.GetString()! : session.RefreshToken,
            ExpiresAt = Expiry(token.RootElement),
        };
    }

    public async Task RevokeAsync(Session session, CancellationToken ct = default)
    {
        if (session.RevocationEndpoint is null) return;
        using var key = new DpopKey(session.DpopKey);
        using var _ = await PostAsync(session.RevocationEndpoint, key, new()
        {
            ["client_id"] = ClientId,
            ["token"] = session.RefreshToken,
        }, ct);
    }

    private sealed record Server(string Issuer, Uri ParEndpoint, Uri AuthorizationEndpoint, Uri TokenEndpoint, Uri? RevocationEndpoint);

    private async Task<Server> DiscoverAsync(Uri pds, CancellationToken ct)
    {
        using var resource = JsonDocument.Parse(await http.GetStringAsync(new Uri(pds, "/.well-known/oauth-protected-resource"), ct));
        var issuer = resource.RootElement.GetProperty("authorization_servers")[0].GetString()!;
        using var doc = JsonDocument.Parse(await http.GetStringAsync(new Uri(Https(issuer), "/.well-known/oauth-authorization-server"), ct));
        var meta = doc.RootElement;
        if (meta.GetProperty("issuer").GetString() != issuer)
            throw new EUforiaException(Texts.SignInServerInconsistent);
        return new(issuer,
            Https(meta.GetProperty("pushed_authorization_request_endpoint").GetString()),
            Https(meta.GetProperty("authorization_endpoint").GetString()),
            Https(meta.GetProperty("token_endpoint").GetString()),
            meta.TryGetProperty("revocation_endpoint", out var revoke) ? Https(revoke.GetString()) : null);
    }

    private static Uri Https(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? uri : throw new EUforiaException(Texts.SignInServerAddress);

    private static void EnsureAccount(JsonElement token, string did, string requested)
    {
        if (token.GetProperty("sub").GetString() != did)
            throw new EUforiaException(Texts.OtherAccount);
        // Der Anbieter lässt Rechte weg, die in seiner gespeicherten Beschreibung der App noch fehlen,
        // etwa kurz nach einer neuen euforia-client-metadata.json. Ohne sie ginge nichts, also lieber gleich melden.
        if (token.TryGetProperty("scope", out var granted) && granted.GetString() is { } scope && MissingScopes(requested, scope) is [var first, ..])
            throw new EUforiaException($"{Texts.ScopeNotGranted} ({first})");
    }

    /// <summary>
    /// Angefragte Rechte, die in den erteilten fehlen. Der Server schreibt Rechte in eigener Form zurück (sortiert,
    /// ein einzelner Wert hinter dem Doppelpunkt, Zeichen kodiert); verglichen werden deshalb die einzelnen Bestandteile,
    /// etwa "rpc aud=* lxm=app.bsky.feed.getTimeline".
    /// </summary>
    public static IReadOnlyList<string> MissingScopes(string requested, string granted)
    {
        var given = Atoms(granted).ToHashSet();
        return [.. Atoms(requested).Where(a => !given.Contains(a)).Distinct()];
    }

    // Später dazugekommen. Ohne sie zeigt die App öffentliche Listen oder bittet erst beim Benutzen um eine neue Anmeldung; eine ältere gilt deshalb weiter.
    private static readonly HashSet<string> Extras =
        [.. new[] { "app.bsky.graph.getFollowers", "app.bsky.graph.getFollows", "app.bsky.actor.searchActors", "app.bsky.feed.sendInteractions" }.Select(m => "rpc aud=* lxm=" + m)];

    /// <summary>Ob die Anmeldung für diese Version reicht.</summary>
    public static bool Suffices(Session session) =>
        session.Scope == Scope || session.Scope is { Length: > 0 } scope && MissingScopes(Scope, scope).All(Extras.Contains);

    /// <summary>Ob die Anmeldung einen bestimmten Aufruf erlaubt.</summary>
    public static bool Allows(Session session, string method) =>
        session.Scope is { } scope && MissingScopes($"rpc?lxm={method}&aud=*", scope).Count == 0;

    private static readonly Dictionary<string, string> PositionalNames = new()
    {
        ["repo"] = "collection", ["rpc"] = "lxm", ["blob"] = "accept", ["account"] = "attr", ["identity"] = "attr", ["include"] = "nsid",
    };

    private static IEnumerable<string> Atoms(string scopes)
    {
        foreach (var scope in scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var query = scope.IndexOf('?');
            var head = query < 0 ? scope : scope[..query];
            var colon = head.IndexOf(':');
            var resource = colon < 0 ? head : head[..colon];
            var values = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            void Add(string key, string value) { if (!values.TryGetValue(key, out var list)) values[key] = list = []; list.Add(Uri.UnescapeDataString(value)); }
            // "transition:generic" und Ähnliches haben keinen benannten Parameter.
            if (colon >= 0) Add(PositionalNames.GetValueOrDefault(resource, ""), head[(colon + 1)..]);
            if (query >= 0)
                foreach (var pair in scope[(query + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
                    if (pair.Split('=', 2) is [var key, var value]) Add(key, value);
            IEnumerable<string> combined = [resource];
            foreach (var (key, list) in values)
                combined = combined.SelectMany(c => list.Select(v => $"{c} {key}={v}"));
            foreach (var atom in combined) yield return atom;
        }
    }

    private static DateTimeOffset Expiry(JsonElement token) =>
        DateTimeOffset.UtcNow.AddSeconds(token.TryGetProperty("expires_in", out var seconds) ? seconds.GetInt32() : 300);

    private async Task<JsonDocument> PostAsync(Uri endpoint, DpopKey key, Dictionary<string, string> form, CancellationToken ct)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new FormUrlEncodedContent(form) };
            request.Headers.Add("DPoP", key.CreateProof(HttpMethod.Post, endpoint, nonces.GetValueOrDefault(endpoint.Authority), null));
            using var response = await http.SendAsync(request, ct);
            if (response.Headers.TryGetValues("DPoP-Nonce", out var values)) nonces[endpoint.Authority] = values.First();

            var body = await response.Content.ReadAsStringAsync(ct);
            if (response.IsSuccessStatusCode) return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);

            var error = ErrorCode(body);
            if (error == "use_dpop_nonce" && attempt == 0) continue;
            if (error == "invalid_grant") throw new SessionExpiredException();
            throw new EUforiaException(Texts.SignInServerError(error ?? ((int)response.StatusCode).ToString()));
        }
    }

    internal static string? ErrorCode(string body)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            return json.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException) { return null; }
    }
}
