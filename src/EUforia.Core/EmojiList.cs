using System.Globalization;
using System.Text;

namespace EUforia.Core;

/// <summary>Ein Emoji der Auswahl.</summary>
/// <param name="Light">Dasselbe mit heller Hautfarbe, wenn es Hautfarben gibt.</param>
/// <param name="Name">In der Sprache der App.</param>
/// <param name="Keywords">Alle Namen und Stichwörter auf Polnisch, Deutsch und Englisch, vereinfacht für die Suche.</param>
public sealed record EmojiItem(string Text, string? Light, string Name, IReadOnlyList<string> Keywords)
{
    /// <summary>Ohne und mit allen Hautfarben; nur das Emoji selbst, wenn es keine gibt.</summary>
    public IReadOnlyList<string> Tones => Light is null ? [Text]
        : [Text, .. new[] { "🏻", "🏼", "🏽", "🏾", "🏿" }.Select(tone => Light.Replace("🏻", tone, StringComparison.Ordinal))];
}

/// <summary>Die Emojis zum Einfügen, geordnet wie auf dem Telefon: Smileys, Personen, Tiere, Essen, Reisen, Aktivitäten, Objekte, Symbole, Flaggen.</summary>
public static class EmojiList
{
    public const int MaxRecent = 36;

    private static (string Language, IReadOnlyList<IReadOnlyList<EmojiItem>> Groups)? loaded;

    public static IReadOnlyList<IReadOnlyList<EmojiItem>> Groups
    {
        get
        {
            if (loaded is not { } list || list.Language != Texts.Language) loaded = list = (Texts.Language, Load());
            return list.Groups;
        }
    }

    /// <summary>Jedes Wort muss am Anfang eines Stichworts stehen. Genaue Treffer kommen zuerst.</summary>
    public static IReadOnlyList<EmojiItem> Find(string query)
    {
        var wanted = Simplify(query).Trim();
        var words = Words(wanted);
        if (words.Length == 0) return [];
        return [.. Groups.SelectMany(g => g).Select(item => (Item: item, Rank: Rank(item, wanted, words))).Where(f => f.Rank < 3).OrderBy(f => f.Rank).Select(f => f.Item)];
    }

    private static int Rank(EmojiItem item, string wanted, string[] words)
    {
        if (item.Keywords.Contains(wanted)) return 0;
        var known = item.Keywords.SelectMany(Words).ToHashSet();
        return words.All(known.Contains) ? 1 : words.All(w => known.Any(k => k.StartsWith(w, StringComparison.Ordinal))) ? 2 : 3;
    }

    /// <summary>Stellt das Gewählte an den Anfang der zuletzt verwendeten.</summary>
    public static List<string> Remember(IEnumerable<string> recent, string emoji) => [.. recent.Where(e => e != emoji).Prepend(emoji).Take(MaxRecent)];

    private static string[] Words(string text) => text.Split([' ', ':', ',', '-', '–', '(', ')', '’', '\'', '“', '”', '„', '.', '!', '&', '/'], StringSplitOptions.RemoveEmptyEntries);

    // "Śnieg" findet man auch als "snieg", "Glück" als "gluck".
    private static string Simplify(string text)
    {
        var simple = new StringBuilder();
        foreach (var c in text.ToLowerInvariant().Replace('ł', 'l').Replace("ß", "ss", StringComparison.Ordinal).Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) simple.Append(c);
        return simple.ToString();
    }

    private static List<IReadOnlyList<EmojiItem>> Load()
    {
        var column = Texts.Language switch { "de" => 3, "en" => 4, _ => 2 };
        var groups = new List<List<EmojiItem>>();
        using var reader = new StreamReader(typeof(EmojiList).Assembly.GetManifestResourceStream("Emojis.txt")!);
        while (reader.ReadLine() is { } line)
        {
            if (line == "#") groups.Add([]);
            if (line.StartsWith('#') && !line.Contains('\t')) continue;
            var fields = line.Split('\t');
            var name = fields[column].Split('|')[0];
            // "Flagge: Polen": im Reiter der Flaggen genügt das Land.
            if (Flags.Split(fields[0]).First().IsFlag && name.IndexOf(": ", StringComparison.Ordinal) is var at and > 0) name = name[(at + 2)..];
            var keywords = fields.Skip(2).SelectMany(f => f.Split('|'))
                .SelectMany(k => k.IndexOf(": ", StringComparison.Ordinal) is var colon and > 0 ? new[] { k, k[(colon + 2)..] } : [k]);
            groups[^1].Add(new(fields[0], fields[1].Length == 0 ? null : fields[1], name, [.. keywords.Select(Simplify).Distinct()]));
        }
        // Länder nach ihrem Namen in der Sprache der App, nicht nach dem englischen Kürzel.
        var byName = StringComparer.Create(Texts.Culture, ignoreCase: true);
        groups[^1] = [.. groups[^1].Where(e => !IsCountry(e)), .. groups[^1].Where(IsCountry).OrderBy(e => e.Name, byName)];
        return [.. groups];

        static bool IsCountry(EmojiItem item) => Flags.Split(item.Text).First().IsFlag;
    }
}
