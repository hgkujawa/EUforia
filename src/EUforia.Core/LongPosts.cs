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

    public static IReadOnlyList<string> Split(string text, int max = PostActions.MaxLength)
    {
        text = text.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
        var parts = new List<string>();
        while (Facets.Length(text) > max)
        {
            var cut = CutAt(text, max);
            parts.Add(text[..cut].Trim());
            text = text[cut..].Trim();
        }
        if (text.Length > 0 || parts.Count == 0) parts.Add(text);
        return parts;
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

/// <summary>Position des gezeigten Beitrags in seiner Kette (ab 1), die Länge und die Fortsetzungen darunter.</summary>
public sealed record SelfChain(int Position, int Count, IReadOnlyList<ThreadReply> Continuation);
