namespace EUforia.Core;

/// <summary>
/// Mischt die Beiträge mehrerer Medien nach Zeit, neueste zuerst, und lädt je Medium nur so weit nach wie nötig.
/// Fällt ein Medium aus, erscheinen die anderen trotzdem.
/// </summary>
public sealed class NewsReader(IReadOnlyList<string> outlets, Func<string, string?, CancellationToken, Task<TimelinePage>> load, Func<AppSettings> settings)
{
    private sealed class Source(string outlet)
    {
        public string Outlet { get; } = outlet;
        public string? Cursor;
        public bool AtEnd;
        public readonly List<Post> Waiting = [];
    }

    private readonly List<Source> sources = [.. outlets.Select(o => new Source(o))];
    private readonly HashSet<string> seen = [];

    /// <summary>Die nächsten Beiträge. Der Cursor sagt nur, ob es weitergeht.</summary>
    public async Task<TimelinePage> NextAsync(CancellationToken ct = default)
    {
        var failures = new List<Exception>();
        await Task.WhenAll(sources.Where(s => s.Waiting.Count == 0 && !s.AtEnd).Select(async source =>
        {
            try
            {
                var page = await load(source.Outlet, source.Cursor, ct);
                source.AtEnd = page.Cursor is null || page.Cursor == source.Cursor;
                source.Cursor = page.Cursor;
                // Angeheftetes steht außer der Reihe, Antworten und Weitergegebenes sind keine eigenen Nachrichten.
                source.Waiting.AddRange(page.Posts.Where(p => !p.IsPinned && p.RepostedBy is null && p.Parent is null).OrderByDescending(p => p.CreatedAt));
            }
            catch (Exception e) when (!ct.IsCancellationRequested) { lock (failures) failures.Add(e); }
        }));
        ct.ThrowIfCancellationRequested();
        if (failures.Count > 0 && failures.Count == sources.Count) throw failures[0];

        // Nur bis dahin zeigen, wo von jedem Medium alles bekannt ist, sonst käme später Neueres nach Älterem.
        var limit = sources.Where(s => !s.AtEnd && s.Waiting.Count > 0).Select(s => s.Waiting[^1].CreatedAt).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
        var ready = sources.SelectMany(s => s.Waiting.Where(p => p.CreatedAt >= limit)).OrderByDescending(p => p.CreatedAt).ToList();
        foreach (var source in sources) source.Waiting.RemoveAll(p => p.CreatedAt >= limit);

        var current = settings();
        var posts = ready.Where(p => !p.AuthorIsMuted && !current.Mutes(p) && !current.HiddenPosts.Contains(p.AtUri)
            // Manche Medien veröffentlichen denselben Artikel mehrmals.
            && (p.Card is null || seen.Add(p.AuthorDid + p.Card.Title.Trim()))).ToList();
        return new(posts, sources.Any(s => !s.AtEnd || s.Waiting.Count > 0) ? $"{++round}" : null);
    }

    private int round;
}
