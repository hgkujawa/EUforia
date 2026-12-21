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
public sealed class Account(HttpClient http, ISessionStore store)
{
    private readonly OAuthClient oauth = new(http);
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? nonce;

    public Session? Session { get; private set; } = store.Load();

    /// <summary>An- oder abgemeldet.</summary>
    public event Action? Changed;

    public async Task SignInAsync(string handle, ICallbackListener listener, Func<Uri, Task> openBrowser, CancellationToken ct = default)
    {
        var session = await oauth.SignInAsync(handle, listener, openBrowser, ct);
        store.Save(session);
        Session = session;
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

    public async Task<TimelinePage> GetTimelineAsync(string? cursor, CancellationToken ct = default)
    {
        var path = "/xrpc/app.bsky.feed.getTimeline?limit=50" + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}");
        using var json = await GetAsync(path, ct);
        return FeedParser.Parse(json.RootElement);
    }

    private async Task<JsonDocument> GetAsync(string path, CancellationToken ct)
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
                throw new EUforiaException($"Der Server meldet einen Fehler ({error ?? ((int)response.StatusCode).ToString()}).");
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
