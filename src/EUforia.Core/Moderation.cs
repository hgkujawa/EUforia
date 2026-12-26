using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static EUforia.Core.FeedParser;

namespace EUforia.Core;

/// <summary>Ein stummgeschaltetes Wort, ein Ausdruck oder ein Tag (ohne #). Wie bei Bluesky in den Einstellungen des Kontos gespeichert.</summary>
public sealed record MutedWord(string Value, bool TagsOnly = false, DateTimeOffset? Expires = null, string? Id = null)
{
    public bool IsActive(DateTimeOffset now) => Expires is null || Expires > now;
}

/// <summary>Stummgeschaltete Wörter lesen, schreiben und auf Beiträge anwenden.</summary>
public static class MutedWords
{
    private const string PrefType = "app.bsky.actor.defs#mutedWordsPref";

    /// <summary>Aus der Antwort von app.bsky.actor.getPreferences.</summary>
    public static List<MutedWord> Parse(JsonElement response)
    {
        var words = new List<MutedWord>();
        foreach (var pref in Items(response, "preferences").Where(p => Str(p, "$type") == PrefType))
            foreach (var item in Items(pref, "items"))
            {
                if (Str(item, "value") is not { Length: > 0 } value) continue;
                var targets = Items(item, "targets").Select(t => t.ValueKind == JsonValueKind.String ? t.GetString() : null).ToList();
                var expires = DateTimeOffset.TryParse(Str(item, "expiresAt"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : (DateTimeOffset?)null;
                words.Add(new(value, !targets.Contains("content"), expires, Str(item, "id")));
            }
        return words;
    }

    /// <summary>
    /// Die Einstellungen für app.bsky.actor.putPreferences: alle bisherigen unverändert, nur die Wörter ersetzt.
    /// Einstellungen anderer Apps gehen so nicht verloren.
    /// </summary>
    public static JsonArray WithWords(JsonElement response, IEnumerable<MutedWord> words)
    {
        var result = new JsonArray();
        foreach (var pref in Items(response, "preferences").Where(p => Str(p, "$type") != PrefType))
            result.Add(JsonNode.Parse(pref.GetRawText()));
        var items = new JsonArray();
        foreach (var word in words)
        {
            var item = new JsonObject
            {
                ["id"] = word.Id ?? NewId(),
                ["value"] = word.Value,
                ["targets"] = word.TagsOnly ? new JsonArray("tag") : new JsonArray("content", "tag"),
                ["actorTarget"] = "all",
            };
            if (word.Expires is { } expires) item["expiresAt"] = expires.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
            items.Add(item);
        }
        result.Add(new JsonObject { ["$type"] = PrefType, ["items"] = items });
        return result;
    }

    private static string NewId() => Guid.NewGuid().ToString("N")[..13];

    /// <summary>
    /// Ob der Beitrag ein aktives Wort enthält. Einzelne Wörter zählen nur als ganzes Wort, Ausdrücke mit Leerzeichen überall;
    /// Groß- und Kleinschreibung spielt keine Rolle. Tags vergleicht die App mit den Hashtags des Beitrags.
    /// </summary>
    public static bool Hides(Post post, IReadOnlyList<MutedWord> words, DateTimeOffset now)
    {
        if (words.Count == 0) return false;
        var whole = post.FullText;
        return Hides(() => string.Concat(whole.Select(s => s.Text)), whole.Where(s => s.Tag is not null).Select(s => s.Tag!).ToList(), words, now);
    }

    /// <summary>Dasselbe für Text ohne Hashtags, etwa ein Thema.</summary>
    public static bool Hides(string text, IReadOnlyList<MutedWord> words, DateTimeOffset now) => words.Count > 0 && Hides(() => text, [], words, now);

    private static bool Hides(Func<string> whole, IReadOnlyList<string> tags, IReadOnlyList<MutedWord> words, DateTimeOffset now)
    {
        string? text = null;
        HashSet<string>? tokens = null;
        foreach (var word in words)
        {
            if (!word.IsActive(now)) continue;
            var value = word.Value.Trim().TrimStart('#');
            if (value.Length == 0) continue;
            if (tags.Contains(value, StringComparer.OrdinalIgnoreCase)) return true;
            if (word.TagsOnly) continue;
            text ??= whole();
            if (value.Any(char.IsWhiteSpace))
            {
                if (text.Contains(value, StringComparison.OrdinalIgnoreCase)) return true;
                continue;
            }
            tokens ??= Tokens(text);
            if (tokens.Contains(value)) return true;
        }
        return false;
    }

    private static HashSet<string> Tokens(string text)
    {
        var tokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var start = -1;
        for (var i = 0; i <= text.Length; i++)
        {
            var inWord = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '#');
            if (inWord && start < 0) start = i;
            else if (!inWord && start >= 0)
            {
                tokens.Add(text[start..i].TrimStart('#'));
                start = -1;
            }
        }
        return tokens;
    }
}

public enum LabelMode { Show, Warn, Hide }

/// <summary>
/// Wie Beiträge mit Inhalten für Erwachsene oder drastischen Bildern erscheinen. Wie bei Bluesky beim Konto gespeichert
/// (adultContentPref, contentLabelPref ohne labelerDid); ohne Zustimmung zu Inhalten für Erwachsene sind diese immer ausgeblendet.
/// </summary>
public sealed record ContentFilters
{
    public bool AdultContent { get; init; }
    public LabelMode Porn { get; init; } = LabelMode.Hide;
    public LabelMode Sexual { get; init; } = LabelMode.Warn;
    public LabelMode Nudity { get; init; } = LabelMode.Show;
    public LabelMode Graphic { get; init; } = LabelMode.Warn;

    private const string AdultType = "app.bsky.actor.defs#adultContentPref";
    private const string LabelType = "app.bsky.actor.defs#contentLabelPref";
    private static readonly string[] Ours = ["porn", "sexual", "nudity", "graphic-media"];

    /// <summary>Die strengste Einstellung unter den Kennzeichnungen des Beitrags.</summary>
    public LabelMode ModeFor(IReadOnlyList<string> labels)
    {
        var mode = LabelMode.Show;
        foreach (var label in labels)
        {
            var next = label switch
            {
                "porn" => AdultContent ? Porn : LabelMode.Hide,
                "sexual" => AdultContent ? Sexual : LabelMode.Hide,
                "nudity" => AdultContent ? Nudity : LabelMode.Hide,
                "graphic-media" or "gore" => Graphic,
                _ => LabelMode.Show,
            };
            if (next > mode) mode = next;
        }
        return mode;
    }

    public static ContentFilters Parse(JsonElement response)
    {
        var filters = new ContentFilters();
        foreach (var pref in Items(response, "preferences"))
        {
            var type = Str(pref, "$type");
            if (type == AdultType) filters = filters with { AdultContent = IsTrue(pref, "enabled") };
            if (type != LabelType || Str(pref, "labelerDid") is not null) continue;
            var mode = Str(pref, "visibility") switch { "hide" => LabelMode.Hide, "warn" => LabelMode.Warn, _ => LabelMode.Show };
            filters = Str(pref, "label") switch
            {
                "porn" => filters with { Porn = mode },
                "sexual" => filters with { Sexual = mode },
                "nudity" => filters with { Nudity = mode },
                "graphic-media" => filters with { Graphic = mode },
                _ => filters,
            };
        }
        return filters;
    }

    /// <summary>Alle Einstellungen unverändert, nur diese ersetzt; Einstellungen für andere Moderationsdienste bleiben.</summary>
    public JsonArray Apply(JsonElement response)
    {
        var result = new JsonArray();
        foreach (var pref in Items(response, "preferences"))
        {
            var type = Str(pref, "$type");
            if (type == AdultType) continue;
            if (type == LabelType && Str(pref, "labelerDid") is null && Ours.Contains(Str(pref, "label"))) continue;
            result.Add(JsonNode.Parse(pref.GetRawText()));
        }
        result.Add(new JsonObject { ["$type"] = AdultType, ["enabled"] = AdultContent });
        foreach (var (label, mode) in new[] { ("porn", Porn), ("sexual", Sexual), ("nudity", Nudity), ("graphic-media", Graphic) })
            result.Add(new JsonObject
            {
                ["$type"] = LabelType, ["label"] = label,
                ["visibility"] = mode switch { LabelMode.Hide => "hide", LabelMode.Warn => "warn", _ => "ignore" },
            });
        return result;
    }
}

/// <summary>Eine eigene Liste und ob ein bestimmtes Konto darin steht (ItemUri: dessen listitem).</summary>
public sealed record ListMembership(string Uri, string Name, bool IsModeration, string? ItemUri);

/// <summary>Eine Moderationsliste, die man abonniert hat: stummgeschaltet oder blockiert.</summary>
public sealed record ModerationList(string Uri, string Name, string Creator, Uri? Avatar, bool Muted, string? BlockUri);

/// <summary>Gründe für eine Meldung, wie com.atproto.moderation.defs sie kennt.</summary>
public enum ReportReason { Spam, Violation, Misleading, Sexual, Rude, Other }

public static class ListParser
{
    public static List<ListMembership> ParseMemberships(JsonElement response) =>
        [.. Items(response, "listsWithMembership")
            .Where(i => Prop(i, "list") is { } l && Str(l, "uri") is not null)
            .Select(i =>
            {
                var list = Prop(i, "list")!.Value;
                return new ListMembership(Str(list, "uri")!, Str(list, "name") is { Length: > 0 } name ? name : "?",
                    Str(list, "purpose") == "app.bsky.graph.defs#modlist", Prop(i, "listItem") is { } item ? Str(item, "uri") : null);
            })];

    public static List<ModerationList> ParseSubscribed(JsonElement response) =>
        [.. Items(response, "lists")
            .Where(l => Str(l, "uri") is not null)
            .Select(l => new ModerationList(Str(l, "uri")!, Str(l, "name") is { Length: > 0 } name ? name : "?",
                Prop(l, "creator") is { } by ? Str(by, "handle") ?? "" : "", Web(Str(l, "avatar")),
                Prop(l, "viewer") is { } v && IsTrue(v, "muted"), Prop(l, "viewer") is { } w ? Str(w, "blocked") : null))];

    public static string ReasonType(ReportReason reason) => "com.atproto.moderation.defs#reason" + reason;
}
