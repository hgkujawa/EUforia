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

    public async Task<IReadOnlyList<Post>> NextAsync(CancellationToken ct = default)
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
            foreach (var post in page.Posts)
            {
                if (!seen.Add(post.AtUri) || settings?.HiddenPosts.Contains(post.AtUri) == true) continue;
                if (settings?.Mutes(post) == true) { Hidden++; continue; }
                // Was jemand im Profil anheftet, zeigt die App immer.
                if (settings is null || post.IsPinned || settings.Accepts(post)) result.Add(post); else Hidden++;
            }
        }
        return result;
    }
}
