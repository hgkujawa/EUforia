using System.Globalization;
using System.Text;
using System.Text.Json;

namespace EUforia.Core;

/// <summary>Ein Stück Text, als Link, Erwähnung (MentionedDid, in Profilbeschreibungen ein Handle) oder Hashtag (Tag, ohne #).</summary>
public sealed record TextSegment(string Text, Uri? Link = null, string? MentionedDid = null, string? Tag = null);
public sealed record Person(string Did, string Name);
public sealed record PostImage(Uri Thumb, Uri Fullsize, string Alt)
{
    /// <summary>Breite geteilt durch Höhe, null wenn der Beitrag sie nicht angibt.</summary>
    public double? Ratio { get; init; }
}
public sealed record LinkCard(Uri Uri, string Title, string Description)
{
    public Uri? Thumb { get; init; }
    /// <summary>Gesetzt, wenn sich der Link direkt im Beitrag abspielen lässt.</summary>
    public Player? Player { get; } = Players.Find(Uri);
    /// <summary>Ein Mini von mu (eine kleine Web-App im Beitrag); EUforia spielt es nicht selbst ab, sondern öffnet es in mu.</summary>
    public bool IsMini { get; init; } = Uri.Host.Equals("tiles.mu.social", StringComparison.OrdinalIgnoreCase);
}
public sealed record QuotedPost(string AuthorName, string AuthorHandle, string Text, string AtUri)
{
    public Uri? Avatar { get; init; }
    public IReadOnlyList<PostImage> Images { get; init; } = [];
    public bool HasVideo { get; init; }
    public LinkCard? Card { get; init; }
    public IReadOnlyList<string> Labels { get; init; } = [];
}
/// <summary>Verweist auf genau eine Fassung eines Eintrags.</summary>
public sealed record PostRef(string Uri, string Cid);

public sealed record Post
{
    public required string AtUri { get; init; }
    public required string Cid { get; init; }
    public PostRef Ref => new(AtUri, Cid);
    /// <summary>Bei Antworten der erste Beitrag der Unterhaltung.</summary>
    public PostRef? Root { get; init; }
    public PostRef? Parent { get; init; }
    /// <summary>Gesetzt bei Teilen eines langen Beitrags aus EUforia.</summary>
    public LongPart? LongPart { get; init; }
    /// <summary>Die weiteren Teile eines langen Beitrags; Text, Bilder und Zähler gehören zum ersten.</summary>
    public IReadOnlyList<Post> Continuation { get; init; } = [];
    /// <summary>Der Text mit allen Teilen.</summary>
    public IReadOnlyList<TextSegment> FullText => LongPosts.Join(this);
    public string? LikeUri { get; init; }
    public string? RepostUri { get; init; }
    public long Likes { get; init; }
    public long Reposts { get; init; }
    public long Replies { get; init; }
    public bool CanReply { get; init; } = true;
    /// <summary>Falsch, wenn der Autor das Zitieren nicht erlaubt.</summary>
    public bool CanQuote { get; init; } = true;
    public bool IsPinned { get; init; }
    public bool AuthorIsMuted { get; init; }
    public required string AuthorDid { get; init; }
    public required string AuthorName { get; init; }
    public required string AuthorHandle { get; init; }
    public Uri? Avatar { get; init; }
    public required DateTimeOffset CreatedAt { get; init; }
    /// <summary>Wann der Server den Beitrag zuerst gesehen hat; davon an läuft die Frist zum Bearbeiten.</summary>
    public DateTimeOffset? IndexedAt { get; init; }
    /// <summary>Gesetzt, wenn der Beitrag nachträglich bearbeitet wurde.</summary>
    public DateTimeOffset? EditedAt { get; init; }
    public required IReadOnlyList<TextSegment> Text { get; init; }
    public required IReadOnlyList<string> Languages { get; init; }
    public Person? RepostedBy { get; init; }
    public Person? ReplyTo { get; init; }
    /// <summary>In der Timeline: Anfang und direkter Vorgänger einer Antwort, soweit der Server sie mitliefert.</summary>
    public Post? ThreadRoot { get; init; }
    public Post? ThreadParent { get; init; }
    /// <summary>Die letzten Kommentare, die die Timeline unter einem Beitrag zeigt.</summary>
    public IReadOnlyList<Post> Comments { get; init; } = [];
    /// <summary>Gesetzt, wenn der Eintrag in der Liste für eine Antwort steht und dieser Beitrag nur darüber gezeigt wird. Danach richten sich Filter und Doppelte.</summary>
    public Post? Subject { get; init; }
    public IReadOnlyList<PostImage> Images { get; init; } = [];
    public LinkCard? Card { get; init; }
    /// <summary>Unter "Gespeichert" abgelegt (Lesezeichen, nur für einen selbst sichtbar).</summary>
    public bool Bookmarked { get; init; }
    /// <summary>Der Feed, aus dem der Beitrag kommt, und was sein Betreiber für eine Rückmeldung dazu mitgeschickt hat.</summary>
    public string? FeedUri { get; init; }
    public string? FeedContext { get; init; }
    public string? FeedRequest { get; init; }
    public QuotedPost? Quote { get; init; }
    public bool HasVideo { get; init; }
    /// <summary>Der Videostrom (HLS) eines direkt hochgeladenen Videos.</summary>
    public Uri? VideoStream { get; init; }
    /// <summary>Kennzeichnungen für Inhalte für Erwachsene oder drastische Bilder.</summary>
    public IReadOnlyList<string> Labels { get; init; } = [];
    public bool HasSensitiveMedia => Labels.Count > 0;
    public required Uri WebUri { get; init; }

    /// <summary>Der Text zum Bearbeiten: gekürzte Links ausgeschrieben, Hashtags und Erwähnungen so, wie sie im Text stehen.</summary>
    public string EditableText => string.Concat(Text.Select(t =>
        t is { Link: { } link, Tag: null, MentionedDid: null } && t.Text != link.OriginalString ? link.OriginalString : t.Text));

    // So lesen Bildschirmleser den Beitrag in der Liste vor.
    public override string ToString() => $"{AuthorName}: {string.Concat(FullText.Select(t => t.Text))}";
}

public sealed record ProfileLink(Uri Uri, string Title, Uri? Icon);

public sealed record Profile(string Name, string Handle, Uri? Avatar)
{
    public Uri? Banner { get; init; }
    public string Description { get; init; } = "";
    public string Pronouns { get; init; } = "";
    public IReadOnlyList<ProfileLink> Links { get; init; } = [];
    public long Followers { get; init; }
    public long Follows { get; init; }
    public long Posts { get; init; }
    public string Did { get; init; } = "";
    /// <summary>Wie viele Feeds und Startpakete das Konto anbietet.</summary>
    public long FeedCount { get; init; }
    public long StarterPackCount { get; init; }
    /// <summary>Der eigene follow-Datensatz, wenn man dem Konto folgt.</summary>
    public string? FollowUri { get; init; }
    public bool YouFollow => FollowUri is not null;
    /// <summary>Ob der Dienst mitgeteilt hat, wie man zu dem Konto steht; ohne Anmeldung fehlt das.</summary>
    public bool KnowsRelation { get; init; }
    public string? BlockUri { get; init; }
    public bool IsMuted { get; init; }
    public bool FollowsYou { get; init; }

    /// <summary>Wer Benachrichtigungen über neue Beiträge abonnieren darf: "followers", "mutuals" oder "none".</summary>
    public string AllowSubscriptions { get; init; } = "followers";
    public ActivitySubscription Subscription { get; init; }

    /// <summary>Ob man sich über neue Beiträge benachrichtigen lassen kann; das erlaubt das Konto selbst.</summary>
    public bool CanSubscribe => AllowSubscriptions switch
    {
        "followers" => YouFollow,
        "mutuals" => YouFollow && FollowsYou,
        _ => false,
    } || Subscription != ActivitySubscription.None;
}

/// <summary>Benachrichtigungen über neue Beiträge eines Kontos.</summary>
public enum ActivitySubscription { None, Posts, PostsAndReplies }

/// <summary>Ein Feed aus der Suche. Feeds sind Beitragslisten, die andere Betreiber nach eigenen Regeln zusammenstellen.</summary>
public sealed record FeedInfo(PinnedFeed Feed, string CreatorHandle, string Description);

/// <summary>Rückmeldung an einen Feed: mehr oder weniger davon.</summary>
public static class FeedRating
{
    public static System.Text.Json.Nodes.JsonObject Body(Post post, bool more)
    {
        var rating = new System.Text.Json.Nodes.JsonObject { ["item"] = post.AtUri, ["event"] = "app.bsky.feed.defs#" + (more ? "requestMore" : "requestLess") };
        if (post.FeedContext is { } context) rating["feedContext"] = context;
        if (post.FeedRequest is { } request) rating["reqId"] = request;
        return new() { ["feed"] = post.FeedUri, ["interactions"] = new System.Text.Json.Nodes.JsonArray(rating) };
    }

    /// <summary>Feeds, die Rückmeldungen annehmen, mit der DID ihres Betreibers (app.bsky.feed.getFeedGenerators).</summary>
    public static string? ServiceOf(JsonElement response) =>
        FeedParser.Items(response, "feeds").Where(f => f.TryGetProperty("acceptsInteractions", out var accepts) && accepts.ValueKind == JsonValueKind.True)
            .Select(f => FeedParser.Str(f, "did")).FirstOrDefault(d => d?.StartsWith("did:", StringComparison.Ordinal) == true);
}

/// <summary>Ein Beitrag mit den Beiträgen, auf die er antwortet, und den direkten Antworten.</summary>
/// <summary>Ein Kommentar mit den Antworten darauf.</summary>
public sealed record ThreadReply(Post Post, IReadOnlyList<ThreadReply> Replies);

public sealed record PostThread(IReadOnlyList<Post> Parents, Post Post, IReadOnlyList<ThreadReply> Replies)
{
    /// <summary>Alle Kommentare nach Zeit, ohne ausgeblendete. Antworten auf Kommentare nennen, wem sie antworten.</summary>
    public List<Post> Linear(Func<Post, bool> shown)
    {
        var all = new List<Post>();
        void Add(IEnumerable<ThreadReply> replies, Post? parent)
        {
            foreach (var reply in replies.Where(r => shown(r.Post)))
            {
                all.Add(parent is null ? reply.Post : reply.Post with { ReplyTo = new(parent.AuthorDid, parent.AuthorName) });
                Add(reply.Replies, reply.Post);
            }
        }
        Add(Replies, null);
        return [.. all.OrderBy(p => p.CreatedAt)];
    }
}

/// <summary>Die Tabs im Profil, in dieser Reihenfolge. "Gefällt mir" gibt es nur im eigenen, Feeds und Startpakete nur, wenn das Konto welche anbietet.</summary>
public enum ProfileTab { Posts, Replies, Media, Videos, Likes, Feeds, StarterPacks }

public static class ProfileTabs
{
    /// <summary>Der Filter für app.bsky.feed.getAuthorFeed.</summary>
    public static string Filter(this ProfileTab tab) => tab switch
    {
        ProfileTab.Replies => "posts_with_replies",
        ProfileTab.Media => "posts_with_media",
        ProfileTab.Videos => "posts_with_video",
        _ => "posts_and_author_threads",
    };
}

public sealed record TimelinePage(IReadOnlyList<Post> Posts, string? Cursor)
{
    /// <summary>
    /// Kommentare stehen nicht für sich, sondern unter ihrem Beitrag, höchstens die letzten zwei.
    /// Weitergegebene Kommentare bleiben einzeln, die hat jemand bewusst geteilt.
    /// </summary>
    public TimelinePage WithLatestComments()
    {
        var result = new List<Post>();
        var byRoot = new Dictionary<string, int>();
        foreach (var post in Posts)
        {
            if (post.Root is null || post.RepostedBy is not null)
            {
                if (post.Root is null && byRoot.ContainsKey(post.AtUri)) continue;
                if (post.Root is null) byRoot[post.AtUri] = result.Count;
                result.Add(post);
                continue;
            }
            if (post.ThreadRoot is not { } root) continue;
            var chain = new List<Post>();
            if (post.ThreadParent is { } parent && parent.AtUri != root.AtUri) chain.Add(parent);
            chain.Add(post with { ThreadRoot = null, ThreadParent = null });
            if (byRoot.TryGetValue(root.AtUri, out var at)) result[at] = result[at] with { Comments = Latest(result[at].Comments.Concat(chain)) };
            else
            {
                byRoot[root.AtUri] = result.Count;
                result.Add(root with { Comments = Latest(chain) });
            }
        }
        return this with { Posts = result };
    }

    /// <summary>
    /// Nur die Antworten, jede unter dem Beitrag, auf den sie antwortet. Spätere Teile langer Antworten fallen weg, der erste steht ja da.
    /// </summary>
    public TimelinePage OnlyReplies() => this with
    {
        Posts = [.. Posts.Where(p => p.Parent is not null && p.RepostedBy is null && !(p.ThreadParent is { } parent && LongPosts.Continues(parent, p)))
            .Select(p => p.ThreadParent is { } parent
                ? parent with { Comments = [p with { ThreadRoot = null, ThreadParent = null }], Subject = p } : p)],
    };

    private static IReadOnlyList<Post> Latest(IEnumerable<Post> comments) =>
        [.. comments.DistinctBy(c => c.AtUri).OrderBy(c => c.CreatedAt).TakeLast(2)];
}

/// <summary>Übersetzt die Antworten von app.bsky.feed.* in das schlanke Modell der App.</summary>
public static class FeedParser
{
    private static readonly HashSet<string> SensitiveLabels = ["porn", "sexual", "nudity", "graphic-media", "gore"];

    public static TimelinePage Parse(JsonElement response)
    {
        var posts = new List<Post>();
        // Timeline: "feed" mit umhüllten Beiträgen, Suche: "posts" mit den Beiträgen selbst.
        foreach (var (item, post) in Items(response, "feed").Select(i => (i, Prop(i, "post")))
            .Concat(Items(response, "posts").Select(p => (p, (JsonElement?)p))))
        {
            // Ein einzelner unerwarteter Beitrag darf nicht die ganze Timeline verhindern.
            try { if (post is { } view) posts.Add(ParseItem(item, view)); }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { }
        }
        return new(posts, Str(response, "cursor"));
    }

    /// <summary>Die Adressen der Beiträge aus einer Seite von "Gefällt mir"-Einträgen.</summary>
    public static (IReadOnlyList<string> Uris, string? Cursor) ParseLikes(JsonElement response) =>
        ([.. Items(response, "records").Select(r => Prop(r, "value") is { } value && Prop(value, "subject") is { } subject ? Str(subject, "uri") : null)
            .OfType<string>().Where(u => u.Contains("/app.bsky.feed.post/", StringComparison.Ordinal)).Distinct()], Str(response, "cursor"));

    /// <summary>Beiträge in der Reihenfolge der Adressen; gelöschte fehlen.</summary>
    public static TimelinePage InOrder(IEnumerable<Post> posts, IReadOnlyList<string> uris, string? cursor)
    {
        var byUri = posts.DistinctBy(p => p.AtUri).ToDictionary(p => p.AtUri);
        return new([.. uris.Select(u => byUri.GetValueOrDefault(u)).OfType<Post>()], cursor);
    }

    /// <summary>Gespeicherte Beiträge (app.bsky.bookmark.getBookmarks); gelöschte oder gesperrte fallen weg.</summary>
    public static TimelinePage ParseBookmarks(JsonElement response)
    {
        var posts = new List<Post>();
        foreach (var bookmark in Items(response, "bookmarks"))
        {
            if (Prop(bookmark, "item") is not { } item || Str(item, "$type") is { } type && type != "app.bsky.feed.defs#postView") continue;
            try { posts.Add(ParsePost(item) with { Bookmarked = true }); }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { }
        }
        return new(posts, Str(response, "cursor"));
    }

    /// <summary>Gefundene Konten (app.bsky.actor.searchActors), ohne solche mit Warnhinweisen für Erwachseneninhalte.</summary>
    public static IReadOnlyList<Profile> ParseActors(JsonElement response) =>
        [.. Items(response, "actors").Where(a => !IsSensitive(a) && Str(a, "did") is not null).Select(ParseProfile)];

    public static Profile ParseProfile(JsonElement profile) =>
        new(DisplayName(profile), Str(profile, "handle") ?? "", Web(Str(profile, "avatar")))
        {
            Banner = Web(Str(profile, "banner")),
            Description = (Str(profile, "description") ?? "").Trim(),
            Pronouns = (Str(profile, "pronouns") ?? "").Trim(),
            Links = ParseLinks(profile),
            Followers = Number(profile, "followersCount"),
            Follows = Number(profile, "followsCount"),
            Posts = Number(profile, "postsCount"),
            Did = Str(profile, "did") ?? "",
            FeedCount = Prop(profile, "associated") is { } offers ? Number(offers, "feedgens") : 0,
            StarterPackCount = Prop(profile, "associated") is { } packs ? Number(packs, "starterPacks") : 0,
            KnowsRelation = Prop(profile, "viewer") is not null,
            FollowUri = Prop(profile, "viewer") is { } viewer ? Str(viewer, "following") : null,
            BlockUri = Prop(profile, "viewer") is { } blocker ? Str(blocker, "blocking") : null,
            IsMuted = Prop(profile, "viewer") is { } muter && IsTrue(muter, "muted"),
            FollowsYou = Prop(profile, "viewer") is { } by && Str(by, "followedBy") is not null,
            AllowSubscriptions = Prop(profile, "associated") is { } associated && Prop(associated, "activitySubscription") is { } allow
                ? Str(allow, "allowSubscriptions") ?? "followers" : "followers",
            Subscription = Prop(profile, "viewer") is { } own && Prop(own, "activitySubscription") is { } sub
                ? (IsTrue(sub, "reply") ? ActivitySubscription.PostsAndReplies : IsTrue(sub, "post") ? ActivitySubscription.Posts : ActivitySubscription.None)
                : ActivitySubscription.None,
        };

    private static IReadOnlyList<ProfileLink> ParseLinks(JsonElement profile)
    {
        var links = Items(profile, "links").Where(l => !IsSensitive(l))
            .Select(l => (Uri: Web(Str(l, "url")), Title: Str(l, "title")?.Trim(), Icon: Web(Str(l, "icon"))))
            .Where(l => l.Uri is not null)
            .Select(l => new ProfileLink(l.Uri!, string.IsNullOrEmpty(l.Title) ? l.Uri!.Host : l.Title, l.Icon))
            .ToList();
        // "website" ist der Vorgänger von "links" und steht noch in älteren Profilen.
        if (links.Count == 0 && Web(Str(profile, "website")) is { } website) links.Add(new(website, website.Host, null));
        return links;
    }

    public static IReadOnlyList<FeedInfo> ParseFeeds(JsonElement response) =>
        [.. Items(response, "feeds")
            .Where(f => Str(f, "uri") is not null && !IsSensitive(f) && !(Prop(f, "creator") is { } creator && IsSensitive(creator)))
            .Select(f => new FeedInfo(
                new(Str(f, "uri")!, Str(f, "displayName") is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : "?", Web(Str(f, "avatar"))),
                Prop(f, "creator") is { } by ? Str(by, "handle") ?? "" : "",
                (Str(f, "description") ?? "").Trim()))];

    private static List<string> SensitiveOf(JsonElement e) =>
        [.. Items(e, "labels").Select(l => Str(l, "val") ?? "").Where(SensitiveLabels.Contains).Distinct()];

    private static bool IsSensitive(JsonElement e) => Items(e, "labels").Any(l => SensitiveLabels.Contains(Str(l, "val") ?? ""));

    public static PostThread ParseThread(JsonElement response)
    {
        if (Prop(response, "thread") is not { } thread || Prop(thread, "post") is not { } main) throw new EUforiaException(Texts.PostNotFound);
        var parents = new List<Post>();
        for (var parent = Prop(thread, "parent"); parent is { } p && Prop(p, "post") is { } view; parent = Prop(p, "parent")) parents.Insert(0, ParsePost(view));
        return new(parents, ParsePost(main), ParseReplies(thread));
    }

    private static List<ThreadReply> ParseReplies(JsonElement thread)
    {
        var replies = new List<ThreadReply>();
        foreach (var reply in Items(thread, "replies"))
        {
            // Gelöschte und blockierte Antworten haben keinen Beitrag.
            try { if (Prop(reply, "post") is { } view) replies.Add(new(ParsePost(view), ParseReplies(reply))); }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { }
        }
        return replies;
    }

    public static Post ParsePost(JsonElement view) => ParseItem(view, view);

    // Gelöschte oder blockierte Beiträge kommen ohne record.
    private static Post? TryParsePost(JsonElement view)
    {
        if (Prop(view, "record") is null) return null;
        try { return ParsePost(view); }
        catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { return null; }
    }

    private static PostRef? ParseRef(JsonElement e) => Str(e, "uri") is { } uri && Str(e, "cid") is { } cid ? new(uri, cid) : null;

    private static Post ParseItem(JsonElement item, JsonElement post)
    {
        var record = post.GetProperty("record");
        var author = post.GetProperty("author");
        var uri = post.GetProperty("uri").GetString()!;

        var viewer = Prop(post, "viewer") ?? default;

        var result = new Post
        {
            Cid = Str(post, "cid") ?? "",
            Root = Prop(record, "reply") is { } thread && Prop(thread, "root") is { } root ? ParseRef(root) : null,
            Parent = Prop(record, "reply") is { } above && Prop(above, "parent") is { } direct ? ParseRef(direct) : null,
            LongPart = ParsePart(record),
            LikeUri = Str(viewer, "like"),
            Bookmarked = IsTrue(viewer, "bookmarked"),
            RepostUri = Str(viewer, "repost"),
            Likes = Number(post, "likeCount"),
            Reposts = Number(post, "repostCount"),
            Replies = Number(post, "replyCount"),
            CanReply = !IsTrue(viewer, "replyDisabled"),
            CanQuote = !IsTrue(viewer, "embeddingDisabled"),
            AuthorIsMuted = Prop(author, "viewer") is { } relation && IsTrue(relation, "muted"),
            IsPinned = Prop(item, "reason") is { } why && Str(why, "$type") == "app.bsky.feed.defs#reasonPin",
            FeedContext = Str(item, "feedContext"),
            FeedRequest = Str(item, "reqId"),
            AtUri = uri,
            AuthorDid = author.GetProperty("did").GetString()!,
            AuthorName = DisplayName(author),
            AuthorHandle = author.GetProperty("handle").GetString()!,
            Avatar = Web(Str(author, "avatar")),
            CreatedAt = DateTimeOffset.TryParse(Str(record, "createdAt") ?? Str(post, "indexedAt"),
                CultureInfo.InvariantCulture, out var created) ? created : DateTimeOffset.UtcNow,
            Text = Segments(Str(record, "text") ?? "", record),
            IndexedAt = DateTimeOffset.TryParse(Str(post, "indexedAt"), CultureInfo.InvariantCulture, out var indexed) ? indexed : null,
            EditedAt = DateTimeOffset.TryParse(Str(post, "editedAt"), CultureInfo.InvariantCulture, out var edited) ? edited : null,
            Languages = [.. Items(record, "langs").Where(l => l.ValueKind == JsonValueKind.String).Select(l => l.GetString()!)],
            RepostedBy = Prop(item, "reason") is { } reason && Prop(reason, "by") is { } by ? ParsePerson(by) : null,
            ReplyTo = Prop(item, "reply") is { } reply && Prop(reply, "parent") is { } parent
                && Prop(parent, "author") is { } parentAuthor ? ParsePerson(parentAuthor) : null,
            ThreadRoot = Prop(item, "reply") is { } context && Prop(context, "root") is { } rootView ? TryParsePost(rootView) : null,
            ThreadParent = Prop(item, "reply") is { } context2 && Prop(context2, "parent") is { } parentView ? TryParsePost(parentView) : null,
            Labels = SensitiveOf(post),
            WebUri = WebLink(author.GetProperty("did").GetString()!, uri),
        };
        result = Prop(post, "embed") is { } embed ? WithEmbed(result, embed) : result;
        // Ein mu-Mini ist eine Linkkarte, deren Eintrag zusätzlich auf das Mini zeigt (embed.external.tile).
        if (result.Card is { } found && (found.IsMini || IsMiniRecord(post))) result = result with { Card = found with { IsMini = true } };
        return result;
    }

    private static LongPart? ParsePart(JsonElement record)
    {
        if (Prop(record, "euforiaPart") is not { } part) return null;
        long index = Number(part, "index"), count = Number(part, "count");
        if (count is < 2 or > LongPosts.MaxParts || index < 1 || index > count) return null;
        return new((int)index, (int)count, Str(part, "before") is { Length: <= 4 } before && string.IsNullOrWhiteSpace(before) ? before : null);
    }

    private static bool IsMiniRecord(JsonElement post)
    {
        if (Prop(post, "record") is not { } record || Prop(record, "embed") is not { } embed) return false;
        if (Prop(embed, "media") is { } media) embed = media;
        return Prop(embed, "external") is { } external && Prop(external, "tile") is { } tile && Str(tile, "uri") is { } uri
            && uri.StartsWith("at://", StringComparison.Ordinal) && uri.Contains("/ing.dasl.masl/", StringComparison.Ordinal);
    }

    private static Post WithEmbed(Post post, JsonElement embed)
    {
        switch (Str(embed, "$type"))
        {
            // Mehr als vier Bilder kommen in einem eigenen Format.
            case "app.bsky.embed.images#view":
            case "app.bsky.embed.gallery#view":
                return post with
                {
                    Images = [.. Items(embed, "images").Concat(Items(embed, "items"))
                        .Select(i => (Thumb: Web(Str(i, "thumb") ?? Str(i, "thumbnail")), Full: Web(Str(i, "fullsize")), Alt: Str(i, "alt") ?? "", Ratio: ParseRatio(i)))
                        .Where(i => i.Thumb is not null)
                        .Select(i => new PostImage(i.Thumb!, i.Full ?? i.Thumb!, i.Alt) { Ratio = i.Ratio })],
                };
            case "app.bsky.embed.video#view":
                return post with
                {
                    HasVideo = true,
                    VideoStream = Web(Str(embed, "playlist")),
                    Images = Web(Str(embed, "thumbnail")) is { } still
                        ? [new(still, post.WebUri, Str(embed, "alt") ?? "Video") { Ratio = ParseRatio(embed) }] : [],
                };
            case "app.bsky.embed.external#view" when Prop(embed, "external") is { } ext && Web(Str(ext, "uri")) is { } target:
                var title = Str(ext, "title");
                if (Players.FindGif(target) is { } gif)
                    return post with { Images = [new(gif.Image, target, title ?? "") { Ratio = gif.Ratio }] };
                return post with
                {
                    Card = new(target, string.IsNullOrWhiteSpace(title) ? target.Host : title, Str(ext, "description") ?? "") { Thumb = Web(Str(ext, "thumb")) },
                };
            case "app.bsky.embed.record#view" when Prop(embed, "record") is { } quoted:
                return post with { Quote = ParseQuote(quoted) };
            case "app.bsky.embed.recordWithMedia#view":
                if (Prop(embed, "media") is { } media) post = WithEmbed(post, media);
                return Prop(embed, "record") is { } outer && Prop(outer, "record") is { } inner
                    ? post with { Quote = ParseQuote(inner) } : post;
            default:
                return post;
        }
    }

    private static QuotedPost? ParseQuote(JsonElement quoted)
    {
        if (Str(quoted, "$type") != "app.bsky.embed.record#viewRecord") return null;
        var author = quoted.GetProperty("author");
        var name = DisplayName(author);
        var handle = author.GetProperty("handle").GetString()!;
        var uri = quoted.GetProperty("uri").GetString()!;
        var did = Str(author, "did") ?? "";
        // Bilder, Video und Linkkarte stehen beim Zitat in einer Liste, sonst gleich aufgebaut wie im Beitrag.
        var media = new Post
        {
            AtUri = uri, Cid = "", AuthorDid = did, AuthorName = name, AuthorHandle = handle,
            CreatedAt = default, Text = [], Languages = [], WebUri = WebLink(did, uri),
        };
        foreach (var embed in Items(quoted, "embeds"))
            if (Str(embed, "$type") != "app.bsky.embed.record#view") media = WithEmbed(media, embed);
        return new(name, handle, Prop(quoted, "value") is { } value ? Str(value, "text") ?? "" : "", uri)
        {
            Avatar = Web(Str(author, "avatar")), Images = media.Images, HasVideo = media.HasVideo, Card = media.Card, Labels = SensitiveOf(quoted),
        };
    }

    /// <summary>Zerlegt den Text anhand der Facets. Deren Positionen sind UTF-8-Bytes, nicht Zeichen.</summary>
    private static List<TextSegment> Segments(string text, JsonElement record)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var links = new List<(int Start, int End, Uri Link, string? Did, string? Tag)>();
        foreach (var facet in Items(record, "facets"))
        {
            if (Prop(facet, "index") is not { } index
                || !index.TryGetProperty("byteStart", out var s) || !s.TryGetInt32(out var start)
                || !index.TryGetProperty("byteEnd", out var e) || !e.TryGetInt32(out var end)
                || start < 0 || end <= start || end > bytes.Length) continue;
            var link = Items(facet, "features").Select(f => (Link: FacetLink(f), Did: Str(f, "did"), Tag: Str(f, "tag"))).FirstOrDefault(l => l.Link is not null);
            if (link.Link is not null) links.Add((start, end, link.Link, link.Did, link.Tag));
        }

        var segments = new List<TextSegment>();
        var position = 0;
        foreach (var (start, end, link, did, tag) in links.OrderBy(l => l.Start))
        {
            if (start < position) continue;
            if (start > position) segments.Add(new(Encoding.UTF8.GetString(bytes, position, start - position)));
            segments.Add(new(Encoding.UTF8.GetString(bytes, start, end - start), link, did, tag));
            position = end;
        }
        if (position < bytes.Length) segments.Add(new(Encoding.UTF8.GetString(bytes, position, bytes.Length - position)));
        return segments;
    }

    private static Uri? FacetLink(JsonElement feature) => Str(feature, "$type") switch
    {
        "app.bsky.richtext.facet#link" => Web(Str(feature, "uri")),
        "app.bsky.richtext.facet#mention" when Str(feature, "did") is { } did => new($"https://bsky.app/profile/{did}"),
        "app.bsky.richtext.facet#tag" when Str(feature, "tag") is { } tag => new($"https://bsky.app/hashtag/{Uri.EscapeDataString(tag)}"),
        _ => null,
    };

    private static Uri WebLink(string did, string atUri) =>
        new($"https://bsky.app/profile/{did}/post/{atUri[(atUri.LastIndexOf('/') + 1)..]}");

    private static Person? ParsePerson(JsonElement person) =>
        Str(person, "did") is { } did && Str(person, "handle") is not null ? new(did, DisplayName(person)) : null;

    private static string DisplayName(JsonElement author) =>
        Str(author, "displayName") is { } name && !string.IsNullOrWhiteSpace(name) ? name.Trim() : Str(author, "handle") ?? "?";

    internal static Uri? Web(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme is "https" or "http") ? uri : null;

    internal static JsonElement? Prop(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    internal static string? Str(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static double? ParseRatio(JsonElement e) =>
        Prop(e, "aspectRatio") is { } ratio && Number(ratio, "width") is > 0 and var width && Number(ratio, "height") is > 0 and var height
            ? (double)width / height : null;

    internal static bool IsTrue(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    internal static long Number(JsonElement e, string name) =>
        e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number) ? number : 0;

    internal static IEnumerable<JsonElement> Items(JsonElement e, string name) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
}
