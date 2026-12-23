namespace EUforia.Core;

/// <summary>Eine Schlagzeile aus dem Bluesky-Konto eines Mediums; der Beitrag gehört dazu.</summary>
public sealed record Headline(string Title, Post Post);

/// <summary>Allgemeine Nachrichten aus Konten, deren Name die eigene Domain des Mediums ist.</summary>
public static class News
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    private static readonly Dictionary<string, string[]> Outlets = new()
    {
        ["pl"] = ["wyborcza.pl", "onet.pl"],
        ["de"] = ["spiegel.de", "zeit.de", "ndr.de"],
        ["en"] = ["theguardian.com", "reuters.com", "euronews.com"],
    };

    // Weitere Medien für die Seite "Aktuelles", die mehr Platz hat als die rechte Spalte.
    private static readonly Dictionary<string, string[]> MoreOutlets = new()
    {
        ["pl"] = ["wyborcza.biz"],
        ["de"] = ["taz.de", "heise.de", "netzpolitik.org", "correctiv.org"],
    };

    /// <summary>Die gewählten Sprachen, für die es Medien gibt.</summary>
    public static IReadOnlyList<string> LanguagesOf(IEnumerable<string> languages) => [.. languages.Distinct().Where(Outlets.ContainsKey)];

    /// <summary>Alle Medien für die Seite "Aktuelles".</summary>
    public static IReadOnlyList<string> OutletsFor(IEnumerable<string> languages) =>
        [.. LanguagesOf(languages).SelectMany(l => Outlets[l].Concat(MoreOutlets.GetValueOrDefault(l) ?? []))];

    /// <summary>Die Medien zu den gewählten Sprachen, je Sprache eine Gruppe.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> For(IEnumerable<string> languages) =>
        [.. languages.Distinct().Where(Outlets.ContainsKey).Select(l => (IReadOnlyList<string>)Outlets[l])];

    /// <summary>
    /// Wählt reihum aus jeder Sprache, darin zuerst die neueste Schlagzeile jedes Mediums, damit niemand die Liste
    /// allein füllt. Nur Beiträge mit Artikel zählen: Dessen Titel ist die Schlagzeile. Viele Medien geben die
    /// Sprache nicht an, darum entscheidet hier das Konto und nicht der Sprachfilter.
    /// </summary>
    public static IReadOnlyList<Headline> Pick(IReadOnlyList<IReadOnlyList<string>> groups, IEnumerable<Post> posts, AppSettings settings, DateTimeOffset now, int count = 5)
    {
        var usable = posts
            .Where(p => p.RepostedBy is null && p.ReplyTo is null && !p.AuthorIsMuted && now - p.CreatedAt <= Window && p.CreatedAt <= now.AddMinutes(5))
            .Where(p => !string.IsNullOrWhiteSpace(p.Card?.Title) && !settings.Mutes(p) && !settings.HiddenPosts.Contains(p.AtUri))
            .Select(p => new Headline(p.Card!.Title.Trim().TrimEnd('|').TrimEnd(), p))
            .OrderByDescending(h => h.Post.CreatedAt)
            .DistinctBy(h => h.Title)
            .ToLookup(h => h.Post.AuthorHandle, StringComparer.OrdinalIgnoreCase);

        var perLanguage = groups.Select(outlets => outlets
            .SelectMany(o => usable[o].Select((h, rank) => (h, rank)))
            .OrderBy(x => x.rank).ThenByDescending(x => x.h.Post.CreatedAt)
            .Select(x => x.h));
        return [.. perLanguage
            .SelectMany((list, language) => list.Select((h, round) => (h, round, language)))
            .OrderBy(x => x.round).ThenBy(x => x.language)
            .Take(count).Select(x => x.h)];
    }
}
