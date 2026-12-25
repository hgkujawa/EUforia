using System.Text.Json;
using static EUforia.Core.FeedParser;

namespace EUforia.Core;

/// <summary>Ein Konto in einer Benachrichtigung.</summary>
public sealed record Actor(string Did, string Name, string Handle, Uri? Avatar)
{
    /// <summary>Wann dieses Konto die Mitteilung ausgelöst hat.</summary>
    public DateTimeOffset At { get; init; }
}

/// <summary>
/// Eine Benachrichtigung. Likes, Weitergaben und neue Follower zum selben Beitrag werden zusammengefasst,
/// Antworten, Erwähnungen, Zitate und abonnierte Beiträge stehen einzeln und zeigen den Beitrag (PostUri).
/// </summary>
public sealed record Notification
{
    public required string Reason { get; init; }
    public required IReadOnlyList<Actor> Authors { get; init; }
    /// <summary>Der eigene Beitrag, der gemocht oder weitergegeben wurde.</summary>
    public string? SubjectUri { get; init; }
    /// <summary>Der neue Beitrag bei Antworten, Erwähnungen, Zitaten und abonnierten Konten.</summary>
    public string? PostUri { get; init; }
    /// <summary>Der Text des neuen Beitrags, für den Hinweis von Windows.</summary>
    public string Text { get; init; } = "";
    public bool IsRead { get; init; }
    public DateTimeOffset At { get; init; }

    public bool ShowsPost => PostUri is not null;
}

public sealed record NotificationPage(IReadOnlyList<Notification> Items, string? Cursor);

public static class NotificationParser
{
    // Diese Gründe gelten einem eigenen Beitrag oder Konto und werden pro Beitrag zusammengefasst.
    private static readonly HashSet<string> Grouped = ["like", "repost", "like-via-repost", "repost-via-repost", "follow"];
    private static readonly HashSet<string> WithPost = ["reply", "mention", "quote", "subscribed-post"];
    private static readonly HashSet<string> Known = [.. Grouped, .. WithPost, "starterpack-joined", "verified", "unverified"];

    public static NotificationPage Parse(JsonElement response)
    {
        var items = new List<Notification>();
        var groups = new Dictionary<(string, string), int>();
        foreach (var n in Items(response, "notifications"))
        {
            var reason = Str(n, "reason") ?? "";
            if (!Known.Contains(reason) || Prop(n, "author") is not { } author || Str(author, "did") is not { } did) continue;
            var actor = new Actor(did, Str(author, "displayName") is { Length: > 0 } name ? name.Trim() : Str(author, "handle") ?? "?",
                Str(author, "handle") ?? "", Web(Str(author, "avatar")));
            var isRead = IsTrue(n, "isRead");
            var at = DateTimeOffset.TryParse(Str(n, "indexedAt"), System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var time) ? time : DateTimeOffset.MinValue;
            actor = actor with { At = at };
            if (Grouped.Contains(reason))
            {
                var key = (reason, Str(n, "reasonSubject") ?? "");
                if (groups.TryGetValue(key, out var index))
                {
                    var group = items[index];
                    if (group.Authors.All(a => a.Did != did))
                        items[index] = group with { Authors = [.. group.Authors, actor], IsRead = group.IsRead && isRead };
                    continue;
                }
                groups[key] = items.Count;
                items.Add(new() { Reason = reason, Authors = [actor], SubjectUri = key.Item2.Length > 0 ? key.Item2 : null, IsRead = isRead, At = at });
            }
            else items.Add(new()
            {
                Reason = reason, Authors = [actor], IsRead = isRead, At = at,
                PostUri = WithPost.Contains(reason) ? Str(n, "uri") : null,
                Text = WithPost.Contains(reason) && Prop(n, "record") is { } record ? Str(record, "text")?.Trim() ?? "" : "",
            });
        }
        return new(items, Str(response, "cursor"));
    }

    /// <summary>Die Beiträge, die eine Seite zum Anzeigen braucht.</summary>
    public static IEnumerable<string> PostsToLoad(IEnumerable<Notification> items) =>
        items.SelectMany(n => new[] { n.PostUri, n.SubjectUri }).OfType<string>().Where(u => u.Contains("/app.bsky.feed.post/")).Distinct();

    /// <summary>Beiträge aus app.bsky.feed.getPosts.</summary>
    public static IEnumerable<Post> ParsePosts(JsonElement response)
    {
        foreach (var view in Items(response, "posts"))
        {
            Post? post = null;
            try { post = ParsePost(view); }
            catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException) { }
            if (post is not null) yield return post;
        }
    }
}
