using System.Text.Json;
using static EUforia.Core.FeedParser;

namespace EUforia.Core;

/// <summary>Ein Thema, über das auf Bluesky gerade viel geschrieben wird. Titel und Beschreibung gibt es nur auf Englisch.</summary>
/// <param name="FeedUri">Der Feed mit den Beiträgen zum Thema.</param>
public sealed record Topic(string Title, string Description, string FeedUri, int Posts)
{
    private const string FeedPath = "/feed/";

    /// <summary>Aus der Antwort von app.bsky.unspecced.getTrends. Themen ohne Feed fehlen, sie ließen sich nicht öffnen.</summary>
    public static IReadOnlyList<Topic> Parse(JsonElement response)
    {
        var topics = new List<Topic>();
        foreach (var trend in Items(response, "trends"))
        {
            if (Str(trend, "displayName")?.Trim() is not { Length: > 0 } title || FeedOf(Str(trend, "link")) is not { } feed) continue;
            topics.Add(new(title, Str(trend, "description")?.Trim() ?? "", feed, trend.TryGetProperty("postCount", out var count) && count.TryGetInt32(out var posts) ? posts : 0));
        }
        return topics;
    }

    /// <summary>Stummgeschaltete Wörter gelten auch für Themen.</summary>
    public bool IsMuted(AppSettings settings, DateTimeOffset now) => MutedWords.Hides($"{Title}\n{Description}", settings.MutedWords, now);

    // Der Link hat die Form /profile/did:plc:…/feed/….
    private static string? FeedOf(string? link)
    {
        const string start = "/profile/did:";
        if (link is null || !link.StartsWith(start, StringComparison.Ordinal) || link.IndexOf(FeedPath, StringComparison.Ordinal) is not (> 0 and var at)) return null;
        var (did, key) = (link["/profile/".Length..at], link[(at + FeedPath.Length)..]);
        return key.Length == 0 || did.Contains('/') || key.Any(c => c is '/' or '?' or '#') ? null : $"at://{did}/app.bsky.feed.generator/{key}";
    }
}
