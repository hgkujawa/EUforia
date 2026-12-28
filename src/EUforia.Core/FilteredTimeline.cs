namespace EUforia.Core;

/// <summary>Lädt so lange nach, bis genug Beiträge in den gewählten Sprachen da sind. Ohne Einstellungen wird nicht gefiltert.</summary>
public sealed class FilteredTimeline(Func<string?, CancellationToken, Task<TimelinePage>> load, AppSettings? settings)
{
    private const int Wanted = 20;
    private const int MaxRequests = 5;
    private readonly HashSet<string> seen = [];
    private string? cursor;

    public bool AtEnd { get; private set; }

    /// <summary>Zahl der Beiträge, die der Sprachfilter bisher ausgeblendet hat.</summary>
    public int Hidden { get; private set; }

    /// <summary>Neue Einstellungen für alles, was ab jetzt geladen wird.</summary>
    public void Use(AppSettings changed) { if (settings is not null) settings = changed; }

    /// <summary>Beiträge der ersten Seite, die seit dem Laden dazugekommen sind und die der Filter durchlässt.</summary>
    public IReadOnlyList<Post> NewIn(TimelinePage first) => [.. first.Posts.Where(post =>
    {
        var subject = post.Subject ?? post;
        return !seen.Contains(subject.AtUri) && (settings is null || settings.Accepts(subject) && !settings.Mutes(post) && !settings.Mutes(subject)
            && !settings.HiddenPosts.Contains(post.AtUri) && !settings.HiddenPosts.Contains(subject.AtUri));
    })];

    /// <param name="found">Bekommt die passenden Beiträge jeder geladenen Seite sofort, nicht erst am Ende.</param>
    public async Task<IReadOnlyList<Post>> NextAsync(CancellationToken ct = default, Action<IReadOnlyList<Post>>? found = null)
    {
        var result = new List<Post>();
        for (var i = 0; i < MaxRequests && result.Count < Wanted && !AtEnd; i++)
        {
            TimelinePage page;
            try { page = await load(cursor, ct); }
            // Schon Gefundenes zeigen; "Mehr laden" setzt später an derselben Stelle an.
            catch (Exception) when (result.Count > 0 && !ct.IsCancellationRequested) { break; }
            AtEnd = page.Cursor is null || page.Cursor == cursor;
            cursor = page.Cursor;
            var before = result.Count;
            foreach (var post in page.Posts)
            {
                var subject = post.Subject ?? post;
                if (!seen.Add(subject.AtUri) || settings?.HiddenPosts.Contains(post.AtUri) == true || settings?.HiddenPosts.Contains(subject.AtUri) == true) continue;
                if (settings?.Mutes(post) == true || settings?.Mutes(subject) == true) { Hidden++; continue; }
                // Was jemand im Profil anheftet, zeigt die App immer.
                if (settings is null || post.IsPinned || settings.Accepts(subject)) result.Add(post); else Hidden++;
            }
            found?.Invoke(result[before..]);
        }
        return result;
    }
}
