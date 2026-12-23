namespace EUforia.Core;

/// <summary>Eine Schlagzeile aus dem Bluesky-Konto eines Mediums; der Beitrag gehört dazu.</summary>
public sealed record Headline(string Title, Post Post);

/// <summary>Ein Medium mit seinem Bluesky-Konto.</summary>
public sealed record NewsOutlet(string Handle, string Name, bool Default = true, bool InColumn = false, bool Satire = false);

/// <summary>Nachrichten aus Konten, deren Name die eigene Domain des Mediums ist.</summary>
public static class News
{
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    // InColumn: auch in der rechten Spalte, die nur Platz für allgemeine Nachrichten hat. Ohne Default muss man die Quelle selbst anhaken.
    private static readonly Dictionary<string, NewsOutlet[]> Outlets = new()
    {
        ["pl"] = [new("wyborcza.pl", "Gazeta Wyborcza", InColumn: true), new("onet.pl", "Onet", InColumn: true), new("wyborcza.biz", "Wyborcza.biz")],
        ["de"] =
        [
            new("spiegel.de", "DER SPIEGEL", InColumn: true), new("zeit.de", "DIE ZEIT", InColumn: true), new("ndr.de", "NDR", InColumn: true),
            new("taz.de", "taz"), new("heise.de", "heise online"), new("netzpolitik.org", "netzpolitik.org"), new("correctiv.org", "CORRECTIV"),
            new("rbb24.de", "rbb24", Default: false), new("nd-aktuell.de", "nd", Default: false), new("freitag.de", "der Freitag", Default: false),
            new("capital.de", "Capital", Default: false), new("spektrum.de", "Spektrum der Wissenschaft", Default: false), new("kicker.de", "kicker", Default: false),
            new("uebermedien.de", "Übermedien", Default: false), new("volksverpetzer.de", "Volksverpetzer", Default: false),
            new("der-postillon.com", "Der Postillon", Default: false, Satire: true), new("titanic-magazin.de", "TITANIC", Default: false, Satire: true),
        ],
        ["en"] = [new("theguardian.com", "The Guardian", InColumn: true), new("reuters.com", "Reuters", InColumn: true), new("euronews.com", "Euronews", InColumn: true)],
    };

    /// <summary>Die gewählten Sprachen, für die es Medien gibt.</summary>
    public static IReadOnlyList<string> LanguagesOf(IEnumerable<string> languages) => [.. languages.Distinct().Where(Outlets.ContainsKey)];

    /// <summary>Alle Medien einer Sprache, auch abgewählte.</summary>
    public static IReadOnlyList<NewsOutlet> AllFor(string language) => Outlets.GetValueOrDefault(language) ?? [];

    public static bool IsChosen(NewsOutlet outlet, AppSettings settings) => settings.NewsOutlets.TryGetValue(outlet.Handle, out var chosen) ? chosen : outlet.Default;

    /// <summary>Die Einstellungen mit einer an- oder abgewählten Quelle. Gespeichert wird nur, was von der Voreinstellung abweicht.</summary>
    public static AppSettings Choose(AppSettings settings, NewsOutlet outlet, bool chosen)
    {
        var choices = settings.NewsOutlets.Where(c => c.Key != outlet.Handle).ToDictionary(c => c.Key, c => c.Value);
        if (chosen != outlet.Default) choices[outlet.Handle] = chosen;
        return settings with { NewsOutlets = choices };
    }

    /// <summary>Die gewählten Medien für die Seite "Aktuelles".</summary>
    public static IReadOnlyList<string> OutletsFor(IEnumerable<string> languages, AppSettings settings) =>
        [.. LanguagesOf(languages).SelectMany(AllFor).Where(o => IsChosen(o, settings)).Select(o => o.Handle)];

    /// <summary>Die gewählten Medien für die rechte Spalte, je Sprache eine Gruppe. Sind dort alle allgemeinen abgewählt, rücken die übrigen nach.</summary>
    public static IReadOnlyList<IReadOnlyList<string>> ForColumn(AppSettings settings) =>
        [.. LanguagesOf(settings.Languages).Select(language =>
        {
            var chosen = AllFor(language).Where(o => IsChosen(o, settings)).ToList();
            var general = chosen.Where(o => o.InColumn).ToList();
            return (IReadOnlyList<string>)[.. (general.Count > 0 ? general : chosen).Select(o => o.Handle)];
        }).Where(group => group.Count > 0)];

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
