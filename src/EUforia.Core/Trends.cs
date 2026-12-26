namespace EUforia.Core;

public sealed record TrendingTag(string Tag, int Posts);

public sealed record ActiveAccount(string Did, string Name, string Handle, Uri? Avatar, int Posts);

/// <summary>Was in der eigenen Timeline gerade los ist: häufige Hashtags und die aktivsten Konten.</summary>
public sealed record Trends(IReadOnlyList<TrendingTag> Tags, IReadOnlyList<ActiveAccount> Accounts)
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    // So viele Hashtags sollen es wenigstens sein.
    private const int FewTags = 4;

    public bool IsEmpty => Tags.Count == 0 && Accounts.Count == 0;

    /// <summary>
    /// Zählt eigene Beiträge der Konten, nicht ihre Reposts, aus den letzten 24 Stunden und nur in den gewählten
    /// Sprachen. Ein Hashtag zählt je Beitrag einmal, Groß- und Kleinschreibung egal. Vorn stehen die, die mehrere
    /// Konten benutzen. Wer wenigen Konten folgt, bekäme so oft gar keine; dann füllen einzelne auf, von jedem Konto höchstens einer.
    /// </summary>
    public static Trends From(IEnumerable<Post> posts, AppSettings settings, string? ownDid, DateTimeOffset now, int tags = 6, int accounts = 5)
    {
        var recent = posts
            .Where(p => p.RepostedBy is null && p.AuthorDid != ownDid && now - p.CreatedAt <= Window && p.CreatedAt <= now.AddMinutes(5))
            .Where(p => settings.Accepts(p) && !settings.Mutes(p) && !settings.HiddenPosts.Contains(p.AtUri))
            .DistinctBy(p => p.AtUri)
            .ToList();

        var ranked = recent
            .SelectMany(p => p.Text.Where(s => s.Tag is { Length: > 0 }).Select(s => s.Tag!).DistinctBy(t => t.ToLowerInvariant()).Select(t => (Tag: t, p.AuthorDid)))
            .GroupBy(t => t.Tag.ToLowerInvariant())
            .Select(g => (Tag: g.GroupBy(t => t.Tag).OrderByDescending(v => v.Count()).First().Key, Posts: g.Count(), Authors: g.Select(t => t.AuthorDid).Distinct().Count(), g.First().AuthorDid))
            .OrderByDescending(t => t.Posts).ThenByDescending(t => t.Authors).ThenBy(t => t.Tag, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var shared = ranked.Where(t => t.Authors >= 2).Take(tags).ToList();
        var tagList = shared
            .Concat(ranked.Where(t => t.Authors == 1).DistinctBy(t => t.AuthorDid).Take(Math.Max(0, FewTags - shared.Count)))
            .Select(t => new TrendingTag(t.Tag, t.Posts))
            .ToList();

        var accountList = recent
            // Ein langer Beitrag zählt einmal, nicht je Teil.
            .Where(p => p.LongPart is not { Index: > 1 })
            .GroupBy(p => p.AuthorDid)
            .Select(g => (First: g.OrderByDescending(p => p.CreatedAt).First(), Posts: g.Count()))
            .Where(a => a.Posts >= 2)
            .OrderByDescending(a => a.Posts).ThenByDescending(a => a.First.CreatedAt)
            .Take(accounts)
            .Select(a => new ActiveAccount(a.First.AuthorDid, a.First.AuthorName, a.First.AuthorHandle, a.First.Avatar, a.Posts))
            .ToList();

        return new(tagList, accountList);
    }
}
