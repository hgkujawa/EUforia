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
        var tags = post.Text.Where(s => s.Tag is not null).Select(s => s.Tag!).ToList();
        string? text = null;
        HashSet<string>? tokens = null;
        foreach (var word in words)
        {
            if (!word.IsActive(now)) continue;
            var value = word.Value.Trim().TrimStart('#');
            if (value.Length == 0) continue;
            if (tags.Contains(value, StringComparer.OrdinalIgnoreCase)) return true;
            if (word.TagsOnly) continue;
            text ??= string.Concat(post.Text.Select(s => s.Text));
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
