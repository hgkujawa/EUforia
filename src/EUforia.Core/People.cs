using System.Text.Json;

namespace EUforia.Core;

/// <summary>Eine Seite mit Konten, etwa Follower oder gefundene Personen.</summary>
public sealed record PeoplePage(IReadOnlyList<Profile> People, string? Cursor)
{
    /// <summary>Follower ("followers"), Gefolgte ("follows").</summary>
    public static PeoplePage Parse(JsonElement response, string list) => new(
        [.. FeedParser.Items(response, list).Where(a => FeedParser.Str(a, "did") is not null).Select(FeedParser.ParseProfile)],
        FeedParser.Str(response, "cursor"));

    /// <summary>Wem ein Beitrag gefällt; dort steckt das Konto jeweils in "actor". Wer ihn geteilt hat, liest Parse mit "repostedBy".</summary>
    public static PeoplePage ParseLikes(JsonElement response) => new(
        [.. FeedParser.Items(response, "likes").Where(l => l.TryGetProperty("actor", out var a) && FeedParser.Str(a, "did") is not null)
            .Select(l => FeedParser.ParseProfile(l.GetProperty("actor")))],
        FeedParser.Str(response, "cursor"));

    /// <summary>Die Konten einer Liste; dort stecken sie jeweils in "subject".</summary>
    public static PeoplePage ParseList(JsonElement response) => new(
        [.. FeedParser.Items(response, "items").Where(i => i.TryGetProperty("subject", out var s) && FeedParser.Str(s, "did") is not null)
            .Select(i => FeedParser.ParseProfile(i.GetProperty("subject")))],
        FeedParser.Str(response, "cursor"));

    /// <summary>Suchergebnisse, ohne Konten mit Warnhinweisen für Erwachseneninhalte.</summary>
    public static PeoplePage ParseSearch(JsonElement response) => new(FeedParser.ParseActors(response), FeedParser.Str(response, "cursor"));

    /// <summary>
    /// Vorschläge (Name oder Handle beginnt so) zuerst, dann die übrigen Treffer, jedes Konto einmal.
    /// Steht ein Konto in beiden, gilt der Treffer: nur er sagt, ob man dem Konto folgt.
    /// </summary>
    public static IReadOnlyList<Profile> Merge(IReadOnlyList<Profile> suggested, IReadOnlyList<Profile> found) =>
        [.. suggested.Select(s => found.FirstOrDefault(f => f.Did == s.Did) ?? s).Concat(found).DistinctBy(p => p.Did)];
}

public enum SearchTab { Posts, Hashtags, People }

/// <summary>Was die Suche je nach Tab sucht.</summary>
public static class SearchQuery
{
    /// <summary>Mit "#" beginnt die Suche bei den Hashtags, mit "@" bei den Personen, sonst null.</summary>
    public static SearchTab? TabFor(string query) => query.TrimStart() is ['#', ..] ? SearchTab.Hashtags : query.TrimStart() is ['@', ..] ? SearchTab.People : null;

    /// <summary>Der Text für den Tab; leer, wenn es dort nichts zu suchen gibt.</summary>
    public static string For(SearchTab tab, string query)
    {
        query = query.Trim();
        // "from:name wort": für Personen zählt der Name, für Hashtags der Rest.
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var from = words.FirstOrDefault(w => w.StartsWith("from:", StringComparison.OrdinalIgnoreCase));
        switch (tab)
        {
            case SearchTab.Hashtags:
                var tag = string.Concat(words.Where(w => w != from).Select(w => w.TrimStart('#', '@')));
                return tag.Length == 0 ? "" : (from is null ? "" : from + " ") + "#" + tag;
            case SearchTab.People:
                return (from is not null ? from[5..] : query).TrimStart('#', '@').Trim();
            default:
                return query;
        }
    }
}
