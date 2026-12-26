using System.Text.Json;
using System.Text.Json.Nodes;

namespace EUforia.Core;

/// <summary>Schreibt Einträge in das eigene Konto.</summary>
public interface IRecordWriter
{
    /// <summary>Legt einen Datensatz an, mit rkey unter diesem Schlüssel statt einem neuen.</summary>
    Task<PostRef> CreateAsync(string collection, JsonObject record, string? rkey = null);
    Task DeleteAsync(string uri);
    /// <summary>Heftet einen Beitrag ans eigene Profil an, null löst ihn.</summary>
    Task PinAsync(PostRef? post);
    Task MuteAsync(string did, bool mute);
    /// <summary>Lädt eine Datei hoch und liefert den Verweis für einen Beitrag.</summary>
    Task<JsonObject> UploadBlobAsync(byte[] data, string mimeType, CancellationToken ct = default);
    /// <summary>Lädt ein Video über den Videodienst hoch, progress meldet Hochladen und Verarbeitung.</summary>
    Task<JsonObject> UploadVideoAsync(Func<Stream> open, string mimeType, IProgress<PublishStep>? progress, CancellationToken ct = default);
}

/// <summary>Ein Video für einen neuen Beitrag.</summary>
public sealed record VideoUpload(Func<Stream> Open, string MimeType, int Width, int Height, string Alt);

/// <summary>Ein Bild für einen neuen Beitrag, schon verkleinert.</summary>
public sealed record ImageUpload(byte[] Data, string MimeType, int Width, int Height, string Alt);

/// <summary>Was sich an einem Beitrag durch eigene Aktionen ändert. Alle Ansichten desselben Beitrags teilen sich ein Objekt.</summary>
public sealed class PostState
{
    public string? LikeUri { get; internal set; }
    public string? RepostUri { get; internal set; }
    public long Likes { get; internal set; }
    public long Reposts { get; internal set; }
    public long Replies { get; internal set; }
    public bool IsPinned { get; internal set; }
    public bool IsDeleted { get; internal set; }
    /// <summary>In den schon geladenen Listen ausgeblendet.</summary>
    public bool IsHidden { get; internal set; }
    internal bool Busy { get; set; }
    internal DateTimeOffset ChangedAt { get; set; }

    public event Action? Changed;

    internal void Notify() => Changed?.Invoke();
}

/// <summary>Likes, Reposts, Antworten und die Aktionen für eigene Beiträge.</summary>
/// <param name="resolveHandle">Findet die DID zu einem Handle, für Erwähnungen in eigenen Beiträgen.</param>
public sealed class PostActions(IRecordWriter writer, Func<string, Task<string?>>? resolveHandle = null)
{
    public const int MaxLength = 300;
    /// <summary>So viele Bilder soll ein Client höchstens anbieten; mehr als ClassicImages gehen nur als Galerie.</summary>
    public const int MaxImages = 10;
    private const int ClassicImages = 4;
    /// <summary>Größte Bilddatei, die Bluesky annimmt.</summary>
    public const int MaxImageBytes = 1_000_000;
    /// <summary>Grenzen von Bluesky für Videos.</summary>
    public const long MaxVideoBytes = 100_000_000;
    public static readonly TimeSpan MaxVideoLength = TimeSpan.FromMinutes(3);
    // So lange kann der Server nach einer Aktion noch den alten Stand liefern.
    private static readonly TimeSpan ServerDelay = TimeSpan.FromSeconds(30);
    private readonly Dictionary<string, PostState> states = [];
    private readonly Dictionary<string, bool> muted = [];

    public PostState StateOf(Post post)
    {
        if (!states.ContainsKey(post.AtUri)) Refresh(post);
        return states[post.AtUri];
    }

    /// <summary>Übernimmt den Stand eines frisch geladenen Beitrags.</summary>
    public void Refresh(Post post)
    {
        if (!states.TryGetValue(post.AtUri, out var state)) state = states[post.AtUri] = new();
        else if (state.Busy || state.ChangedAt + ServerDelay > DateTimeOffset.UtcNow) return;
        (state.LikeUri, state.RepostUri) = (post.LikeUri, post.RepostUri);
        (state.Likes, state.Reposts, state.Replies) = (post.Likes, post.Reposts, post.Replies);
        if (post.IsPinned) state.IsPinned = true;
        state.IsHidden = false;
        state.Notify();
    }

    public void Clear()
    {
        states.Clear();
        muted.Clear();
    }

    public Task ToggleLikeAsync(Post post) => ToggleAsync(post, "app.bsky.feed.like", s => s.LikeUri,
        (s, uri, change) => { s.LikeUri = uri; s.Likes += change; });

    public Task ToggleRepostAsync(Post post) => ToggleAsync(post, "app.bsky.feed.repost", s => s.RepostUri,
        (s, uri, change) => { s.RepostUri = uri; s.Reposts += change; });

    // Die Anzeige wechselt sofort und kehrt bei einem Fehler zurück.
    private async Task ToggleAsync(Post post, string collection, Func<PostState, string?> get, Action<PostState, string?, int> set)
    {
        var state = StateOf(post);
        if (state.Busy) return;
        state.Busy = true;
        var old = get(state);
        set(state, old is null ? "" : null, old is null ? 1 : -1);
        state.Notify();
        try
        {
            if (old is null) set(state, (await writer.CreateAsync(collection, new() { ["subject"] = Json(post.Ref) })).Uri, 0);
            else await writer.DeleteAsync(old);
        }
        catch
        {
            set(state, old, old is null ? -1 : 1);
            throw;
        }
        finally { Done(state); }
    }

    /// <summary>Veröffentlicht eine Antwort und liefert sie so, wie sie der Server später zurückgibt.</summary>
    public Task<Post> ReplyAsync(Post parent, string text, string language, Profile author, string authorDid, InteractionSettings? interactions = null) =>
        PublishAsync(text, language, parent, author, authorDid, interactions: interactions);

    /// <summary>Veröffentlicht einen Beitrag oder, mit parent, eine Antwort. Mit quote steht der zitierte Beitrag darunter. ct bricht nur das Hochladen ab.</summary>
    public async Task<Post> PublishAsync(string text, string language, Post? parent, Profile author, string authorDid,
        IReadOnlyList<ImageUpload>? images = null, VideoUpload? video = null, IProgress<PublishStep>? progress = null,
        InteractionSettings? interactions = null, LinkDraft? link = null, ImageUpload? linkImage = null, Post? quote = null,
        IReadOnlyCollection<string>? labels = null, LongPart? part = null, CancellationToken ct = default)
    {
        text = text.Trim();
        var record = new JsonObject { ["text"] = text };
        if (part is not null)
        {
            record["euforiaPart"] = new JsonObject { ["index"] = part.Index, ["count"] = part.Count };
            if (part.Before is { Length: <= 4 } before) record["euforiaPart"]!["before"] = before;
        }
        if (PostLanguages.Split(language) is { Count: > 0 } languages) record["langs"] = new JsonArray([.. languages.Select(l => (JsonNode)l)]);
        if (images is { Count: > 0 })
        {
            // Bis vier Bilder das alte Format, das auch ältere Clients anzeigen.
            var gallery = images.Count > ClassicImages;
            var list = new JsonArray();
            var count = Math.Min(images.Count, MaxImages);
            foreach (var image in images.Take(MaxImages))
            {
                progress?.Report(new(Texts.ImageUploading(list.Count + 1, count), (double)list.Count / count));
                var item = new JsonObject
                {
                    ["image"] = await writer.UploadBlobAsync(image.Data, image.MimeType, ct),
                    ["alt"] = image.Alt.Trim(),
                    ["aspectRatio"] = new JsonObject { ["width"] = image.Width, ["height"] = image.Height },
                };
                if (gallery) item["$type"] = "app.bsky.embed.gallery#image";
                list.Add(item);
            }
            record["embed"] = gallery
                ? new JsonObject { ["$type"] = "app.bsky.embed.gallery", ["items"] = list }
                : new JsonObject { ["$type"] = "app.bsky.embed.images", ["images"] = list };
        }
        else if (video is not null)
        {
            var embed = new JsonObject { ["$type"] = "app.bsky.embed.video", ["video"] = await writer.UploadVideoAsync(video.Open, video.MimeType, progress, ct) };
            if (video.Alt.Trim() is { Length: > 0 } alt) embed["alt"] = alt;
            if (video is { Width: > 0, Height: > 0 }) embed["aspectRatio"] = new JsonObject { ["width"] = video.Width, ["height"] = video.Height };
            record["embed"] = embed;
        }
        else if (link is not null)
        {
            var external = new JsonObject { ["uri"] = link.Uri, ["title"] = link.Title, ["description"] = link.Description };
            if (linkImage is not null) external["thumb"] = await writer.UploadBlobAsync(linkImage.Data, linkImage.MimeType, ct);
            record["embed"] = new JsonObject { ["$type"] = "app.bsky.embed.external", ["external"] = external };
        }
        if (labels is { Count: > 0 })
            record["labels"] = new JsonObject
            {
                ["$type"] = "com.atproto.label.defs#selfLabels",
                ["values"] = new JsonArray([.. labels.Select(l => new JsonObject { ["val"] = l })]),
            };
        if (quote is not null)
        {
            var quoted = new JsonObject { ["$type"] = "app.bsky.embed.record", ["record"] = Json(quote.Ref) };
            // Zusammen mit Bildern, Video oder Linkkarte braucht das Zitat eine gemeinsame Hülle.
            if (record["embed"] is { } media)
            {
                record.Remove("embed");
                quoted = new JsonObject { ["$type"] = "app.bsky.embed.recordWithMedia", ["record"] = quoted, ["media"] = media };
            }
            record["embed"] = quoted;
        }
        if (parent is not null) record["reply"] = new JsonObject { ["root"] = Json(parent.Root ?? parent.Ref), ["parent"] = Json(parent.Ref) };
        // Ab hier entsteht der Beitrag, abbrechen ginge nur noch durch Löschen.
        ct.ThrowIfCancellationRequested();
        progress?.Report(part is null ? new(Texts.Publishing(parent is not null), CanCancel: false) : new(Texts.PublishingPart(part.Index, part.Count), (part.Index - 1.0) / part.Count, false));
        if (await Facets.DetectAsync(text, resolveHandle) is { Count: > 0 } facets) record["facets"] = facets;
        var created = await writer.CreateAsync("app.bsky.feed.post", record);
        if (interactions is not null)
        {
            // Kommentare lassen sich nur für den ersten Beitrag eines Threads begrenzen, Zitate für jeden.
            var rkey = created.Uri[(created.Uri.LastIndexOf('/') + 1)..];
            try
            {
                if (parent is null && interactions.Threadgate(created.Uri) is { } threadgate)
                    await writer.CreateAsync("app.bsky.feed.threadgate", threadgate, rkey);
                if (interactions.Postgate(created.Uri) is { } postgate)
                    await writer.CreateAsync("app.bsky.feed.postgate", postgate, rkey);
            }
            catch
            {
                // Lieber kein Beitrag als einer, den mehr Leute kommentieren dürfen als gewollt.
                try { await writer.DeleteAsync(created.Uri); } catch { }
                throw;
            }
        }

        if (parent is not null)
        {
            var state = StateOf(parent);
            state.Replies++;
            Done(state);
        }
        return FeedParser.ParsePost(JsonSerializer.SerializeToElement(new JsonObject
        {
            ["uri"] = created.Uri,
            ["cid"] = created.Cid,
            ["author"] = new JsonObject
            {
                ["did"] = authorDid, ["handle"] = author.Handle, ["displayName"] = author.Name, ["avatar"] = author.Avatar?.ToString(),
            },
            ["record"] = record.DeepClone(),
        }));
    }

    /// <summary>
    /// Ein langer Beitrag: der erste Teil wie ein normaler Beitrag (mit Bildern, Video oder Linkkarte),
    /// jeder weitere als Antwort auf den vorigen. Liefert den ganzen Beitrag. Die Teile kommen aus <see cref="LongPosts.Cut"/>.
    /// </summary>
    public async Task<Post> PublishLongAsync(IReadOnlyList<(string Before, string Text)> parts, string language, Post? parent, Profile author, string authorDid,
        IReadOnlyList<ImageUpload>? images = null, VideoUpload? video = null, IProgress<PublishStep>? progress = null,
        InteractionSettings? interactions = null, LinkDraft? link = null, ImageUpload? linkImage = null, Post? quote = null,
        IReadOnlyCollection<string>? labels = null, CancellationToken ct = default)
    {
        LongPart? Mark(int i) => parts.Count == 1 ? null : new(i + 1, parts.Count, i == 0 ? null : parts[i].Before);
        var first = await PublishAsync(parts[0].Text, language, parent, author, authorDid, images, video, progress, interactions, link, linkImage, quote, labels, Mark(0), ct);
        var rest = new List<Post>();
        for (var i = 1; i < parts.Count; i++)
            rest.Add(await PublishAsync(parts[i].Text, language, rest.LastOrDefault() ?? first, author, authorDid, progress: progress, interactions: interactions, part: Mark(i)));
        return LongPosts.Combine(first, rest);
    }

    /// <summary>Löscht einen Beitrag, bei langen alle Teile, vom letzten an.</summary>
    public async Task DeleteAsync(Post post)
    {
        foreach (var part in post.Continuation.Reverse()) await writer.DeleteAsync(part.AtUri);
        await writer.DeleteAsync(post.AtUri);
        var state = StateOf(post);
        state.IsDeleted = true;
        Done(state);
    }

    public async Task TogglePinAsync(Post post)
    {
        var state = StateOf(post);
        if (state.Busy) return;
        state.Busy = true;
        try
        {
            var pin = !state.IsPinned;
            await writer.PinAsync(pin ? post.Ref : null);
            // Es gibt immer nur einen angehefteten Beitrag im eigenen Profil.
            foreach (var (uri, other) in states) if (uri.StartsWith($"at://{post.AuthorDid}/", StringComparison.Ordinal)) other.IsPinned = false;
            state.IsPinned = pin;
        }
        finally { Done(state); }
    }

    public void Hide(Post post, bool hide)
    {
        var state = StateOf(post);
        state.IsHidden = hide;
        state.Notify();
    }

    /// <summary>Stummgeschaltete Konten lässt der Server aus den Listen weg, die geladenen Beiträge blendet die App selbst aus.</summary>
    public Task MuteAsync(Post post, bool mute) => MuteAccountAsync(post.AuthorDid, mute);

    public async Task MuteAccountAsync(string did, bool mute)
    {
        await writer.MuteAsync(did, mute);
        muted[did] = mute;
        foreach (var (uri, state) in states)
        {
            if (!uri.StartsWith($"at://{did}/", StringComparison.Ordinal)) continue;
            state.IsHidden = mute;
            state.Notify();
        }
    }

    public bool IsMuted(Post post) => muted.GetValueOrDefault(post.AuthorDid, post.AuthorIsMuted);

    public bool IsMuted(string did, bool known) => muted.GetValueOrDefault(did, known);

    /// <summary>Folgen oder Blockieren: ein Datensatz mit dem Konto als subject. Liefert dessen Adresse, zum späteren Löschen.</summary>
    public async Task<string> RelateAsync(string collection, string did) =>
        (await writer.CreateAsync(collection, new JsonObject { ["subject"] = did })).Uri;

    public Task UnrelateAsync(string uri) => writer.DeleteAsync(uri);

    private static void Done(PostState state)
    {
        state.Busy = false;
        state.ChangedAt = DateTimeOffset.UtcNow;
        state.Notify();
    }

    private static JsonObject Json(PostRef post) => new() { ["uri"] = post.Uri, ["cid"] = post.Cid };
}
