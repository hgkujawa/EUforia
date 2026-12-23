using System.Globalization;

namespace EUforia.Core;

/// <summary>
/// Lange Beiträge: Text über 300 Zeichen wird in Teile zerlegt, die als Kette eigener Antworten erscheinen,
/// so wie mu und Bluesky einen "Thread" zeigen. Getrennt wird bevorzugt an Absätzen, dann an Satzenden, dann an Wörtern.
/// </summary>
public static class LongPosts
{
    /// <summary>Höchstens so viele Teile hat ein langer Beitrag.</summary>
    public const int MaxParts = 10;

    public static IReadOnlyList<string> Split(string text, int max = PostActions.MaxLength) => [.. Cut(text, max).Select(p => p.Text)];

    /// <summary>Die Teile, jeweils mit dem Leerraum, der im Original davor stand. Damit lässt sich der Text genau wieder zusammensetzen.</summary>
    public static IReadOnlyList<(string Before, string Text)> Cut(string text, int max = PostActions.MaxLength)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var parts = new List<(string, string)>();
        var before = "";
        while (Facets.Length(text) > max)
        {
            var cut = CutAt(text, max);
            var part = text[..cut].TrimEnd();
            var rest = text[cut..].TrimStart();
            parts.Add((before, part));
            before = text[part.Length..(text.Length - rest.Length)];
            text = rest;
        }
        if (text.Length > 0 || parts.Count == 0) parts.Add((before, text));
        return parts;
    }

    // Andere Apps vermerken die Teile nicht. Dort gehört zusammen, was jemand in einem Zug veröffentlicht hat.
    private static readonly TimeSpan InOneGo = TimeSpan.FromSeconds(30);

    /// <summary>Ob next den Text von previous fortsetzt. Teile mit eigenen Bildern, Links oder Zitaten bleiben für sich.</summary>
    public static bool Continues(Post previous, Post next)
    {
        if (next.AuthorDid != previous.AuthorDid || next.Parent?.Uri != previous.AtUri) return false;
        if (next.Images.Count > 0 || next.HasVideo || next.Card is not null || next.Quote is not null || next.Text.Count == 0) return false;
        if (next.LongPart is { } part) return previous.LongPart is { } before && part.Index == before.Index + 1 && part.Count == before.Count;
        var gap = next.CreatedAt - previous.CreatedAt;
        return previous.LongPart is null && gap >= TimeSpan.Zero && gap <= InOneGo;
    }

    /// <summary>Der erste Teil mit den übrigen Teilen; Antworten zählen zusammen, ohne die Teile selbst.</summary>
    public static Post Combine(Post first, IReadOnlyList<Post> rest) => rest.Count == 0 ? first with { Continuation = [] } : first with
    {
        Continuation = rest,
        Replies = Math.Max(0, first.Replies + rest.Sum(p => p.Replies) - rest.Count),
    };

    /// <summary>Der ganze Text als ein Stück.</summary>
    internal static IReadOnlyList<TextSegment> Join(Post post)
    {
        if (post.Continuation.Count == 0) return post.Text;
        var text = new List<TextSegment>(post.Text);
        foreach (var next in post.Continuation)
        {
            text.Add(new(next.LongPart?.Before ?? Guess(text, next.Text)));
            text.AddRange(next.Text);
        }
        return text;
    }

    // Ohne Vermerk: mitten im Satz geht es in derselben Zeile weiter, sonst mit einem neuen Absatz.
    private static string Guess(List<TextSegment> before, IReadOnlyList<TextSegment> after)
    {
        var end = before.LastOrDefault(s => s.Text.Length > 0)?.Text[^1] ?? ' ';
        var start = after.FirstOrDefault(s => s.Text.Length > 0)?.Text[0] ?? ' ';
        return char.IsLower(start) && !".!?…:".Contains(end) ? " " : "\n\n";
    }

    /// <summary>Setzt lange Beiträge und lange Kommentare einer Unterhaltung zusammen.</summary>
    public static PostThread Merge(PostThread thread)
    {
        var parents = new List<Post>();
        foreach (var parent in thread.Parents)
        {
            if (parents.Count > 0 && Continues(parents[^1].Continuation.LastOrDefault() ?? parents[^1], parent))
                parents[^1] = Combine(parents[^1], [.. parents[^1].Continuation, parent]);
            else parents.Add(parent);
        }
        var main = Merge(new ThreadReply(thread.Post, thread.Replies));
        return new(parents, main.Post, main.Replies);
    }

    private static ThreadReply Merge(ThreadReply reply)
    {
        var rest = new List<Post>();
        var others = new List<ThreadReply>();
        for (var current = reply; ;)
        {
            var next = current.Replies.Where(r => Continues(current.Post, r.Post)).OrderBy(r => r.Post.CreatedAt).FirstOrDefault();
            others.AddRange(current.Replies.Where(r => r != next));
            if (next is null) break;
            rest.Add(next.Post);
            current = next;
        }
        return new(Combine(reply.Post, rest), [.. others.Select(Merge)]);
    }

    /// <summary>Die Adresse des ersten Teils, wenn der gezeigte Beitrag ein späterer Teil ist.</summary>
    public static string? StartOf(PostThread thread)
    {
        var first = thread.Post;
        for (var i = thread.Parents.Count - 1; i >= 0 && Continues(thread.Parents[i], first); i--) first = thread.Parents[i];
        return first == thread.Post ? null : first.AtUri;
    }

    /// <summary>
    /// Ersetzt in einer Liste den ersten Teil langer Beiträge durch den ganzen Beitrag und nimmt die übrigen Teile heraus.
    /// Was die Seite nicht schon enthält, wird nachgeladen; klappt das nicht, bleibt der Beitrag, wie er ist.
    /// </summary>
    public static async Task<TimelinePage> JoinAsync(TimelinePage page, Func<string, CancellationToken, Task<PostThread>> load, CancellationToken ct = default)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        using var gate = new SemaphoreSlim(4);
        var known = page.Posts.Concat(page.Posts.SelectMany(p => p.Comments)).ToList();

        async Task<Post> CompleteAsync(Post post)
        {
            if (post.LongPart is { Index: > 1 }) return post;
            var rest = new List<Post>();
            for (var last = post; known.Find(p => Continues(last, p)) is { } next; last = next) rest.Add(next);
            var complete = post.LongPart is { } part ? rest.Count == part.Count - 1 : rest.Count > 0 && rest[^1].Replies == 0;
            // Ohne Vermerk verrät nur eine baldige eigene Antwort in der Timeline, dass es weitergeht.
            var likely = post.LongPart is not null || rest.Count > 0 || post.Comments.Any(c => c.AuthorDid == post.AuthorDid
                && c.CreatedAt >= post.CreatedAt && c.CreatedAt - post.CreatedAt <= InOneGo * MaxParts);
            if (!complete && likely)
            {
                try
                {
                    await gate.WaitAsync(limit.Token);
                    try { rest = [.. Merge(await load(post.AtUri, limit.Token)).Post.Continuation]; }
                    finally { gate.Release(); }
                }
                catch (Exception) when (!ct.IsCancellationRequested) { }
            }
            if (rest.Count == 0) return post;
            return Combine(post, rest) with { Comments = [.. post.Comments.Where(c => rest.All(r => r.AtUri != c.AtUri))] };
        }

        var posts = await Task.WhenAll(page.Posts.Select(CompleteAsync));
        var used = posts.SelectMany(p => p.Continuation).Select(p => p.AtUri).ToHashSet();
        return page with { Posts = [.. posts.Where(p => p.RepostedBy is not null || !used.Contains(p.AtUri))] };
    }

    // Wo der erste Teil endet: an der letzten guten Stelle, die noch hineinpasst.
    private static int CutAt(string text, int max)
    {
        // Ende des Bereichs, der höchstens max Schriftzeichen hat (Emoji zählen als eines).
        var limit = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        for (var count = 0; count < max && elements.MoveNext(); count++) limit = elements.ElementIndex + ((string)elements.Current).Length;
        var window = text[..limit];
        int Best(Func<int, bool> good)
        {
            for (var i = window.Length - 1; i > max / 3; i--) if (good(i)) return i + 1;
            return -1;
        }
        var paragraph = Best(i => window[i] == '\n' && i > 0 && window[i - 1] == '\n');
        if (paragraph > 0) return paragraph;
        var line = Best(i => window[i] == '\n');
        if (line > 0) return line;
        var sentence = Best(i => window[i] == ' ' && i > 0 && ".!?…".Contains(window[i - 1]));
        if (sentence > 0) return sentence;
        var word = Best(i => char.IsWhiteSpace(window[i]));
        return word > 0 ? word : limit;
    }

    /// <summary>
    /// Die Kette eigener Antworten, die einen Beitrag fortsetzt: beginnt beim ersten Beitrag des Threads und geht,
    /// solange derselbe Autor sich selbst antwortet. Null, wenn der Beitrag nicht Teil einer solchen Kette ist.
    /// </summary>
    public static SelfChain? ChainOf(PostThread thread)
    {
        var author = thread.Post.AuthorDid;
        // Nur wenn der ganze Weg von oben vom selben Autor stammt, wie bei mu ("opThread").
        if (thread.Parents.Any(p => p.AuthorDid != author)) return null;
        var below = new List<ThreadReply>();
        for (var replies = thread.Replies; ;)
        {
            var next = replies.Where(r => r.Post.AuthorDid == author).OrderBy(r => r.Post.CreatedAt).FirstOrDefault();
            if (next is null) break;
            below.Add(next);
            replies = next.Replies;
        }
        var count = thread.Parents.Count + 1 + below.Count;
        return count < 2 ? null : new SelfChain(thread.Parents.Count + 1, count, below);
    }
}

/// <summary>
/// Vermerk von EUforia im Beitrag selbst: der wievielte Teil von wie vielen, und welcher Leerraum davor stand.
/// Andere Apps übergehen das Feld.
/// </summary>
public sealed record LongPart(int Index, int Count, string? Before);

/// <summary>Position des gezeigten Beitrags in seiner Kette (ab 1), die Länge und die Fortsetzungen darunter.</summary>
public sealed record SelfChain(int Position, int Count, IReadOnlyList<ThreadReply> Continuation);
