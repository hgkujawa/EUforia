using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EUforia.Core;

/// <summary>Macht Webadressen, Hashtags und @Handles in Texten anklickbar.</summary>
public static partial class Facets
{
    // Ein Handle hat mindestens einen Punkt, so werden "@name" anderer Netze nicht für Bluesky gehalten.
    [GeneratedRegex(@"(?<=^|[\s(])(?:https?://[^\s]+|#[\p{L}\p{N}_]*\p{L}[\p{L}\p{N}_]*|@(?:[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\.)+[a-zA-Z][a-zA-Z0-9-]*)")]
    private static partial Regex Pattern { get; }

    private enum Kind { Link, Tag, Mention }

    // Fundstellen samt Art, Satzzeichen am Ende gehören zum Satz, nicht zur Adresse.
    private static IEnumerable<(int Index, string Value, Kind Kind)> Find(string text)
    {
        foreach (Match match in Pattern.Matches(text))
        {
            var value = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', '"', '\'', '-');
            var kind = value[0] switch { '#' => Kind.Tag, '@' => Kind.Mention, _ => Kind.Link };
            if (kind == Kind.Link && !Uri.TryCreate(value, UriKind.Absolute, out _)) continue;
            if (kind == Kind.Mention && !value.Contains('.')) continue;
            yield return (match.Index, value, kind);
        }
    }

    /// <summary>Die Links im Text, in ihrer Reihenfolge.</summary>
    public static IEnumerable<string> Links(string text) => Find(text).Where(f => f.Kind == Kind.Link).Select(f => f.Value);

    /// <summary>Facets für einen eigenen Text. Handles werden über resolve zu DIDs, unbekannte bleiben einfacher Text.</summary>
    public static async Task<JsonArray> DetectAsync(string text, Func<string, Task<string?>>? resolve)
    {
        var facets = new JsonArray();
        foreach (var (index, value, kind) in Find(text))
        {
            JsonObject feature;
            if (kind == Kind.Mention)
            {
                string? did = null;
                try { did = resolve is null ? null : await resolve(value[1..]); } catch { }
                if (did is null) continue;
                feature = new() { ["$type"] = "app.bsky.richtext.facet#mention", ["did"] = did };
            }
            else feature = kind == Kind.Tag
                ? new() { ["$type"] = "app.bsky.richtext.facet#tag", ["tag"] = value[1..] }
                : new() { ["$type"] = "app.bsky.richtext.facet#link", ["uri"] = value };
            var start = Encoding.UTF8.GetByteCount(text.AsSpan(0, index));
            facets.Add(new JsonObject
            {
                ["index"] = new JsonObject { ["byteStart"] = start, ["byteEnd"] = start + Encoding.UTF8.GetByteCount(value) },
                ["features"] = new JsonArray(feature),
            });
        }
        return facets;
    }

    public static JsonArray Detect(string text) => DetectAsync(text, null).GetAwaiter().GetResult();

    /// <summary>Zerlegt Text ohne Facets, etwa eine Profilbeschreibung. Handles stehen dann statt einer DID im Segment.</summary>
    public static List<TextSegment> Split(string text)
    {
        var segments = new List<TextSegment>();
        var position = 0;
        foreach (var (index, value, kind) in Find(text))
        {
            if (index > position) segments.Add(new(text[position..index]));
            segments.Add(kind switch
            {
                Kind.Tag => new(value, new($"https://bsky.app/hashtag/{Uri.EscapeDataString(value[1..])}"), Tag: value[1..]),
                Kind.Mention => new(value, new($"https://bsky.app/profile/{value[1..]}"), value[1..]),
                _ => new(value, new(value)),
            });
            position = index + value.Length;
        }
        if (position < text.Length) segments.Add(new(text[position..]));
        return segments;
    }

    /// <summary>Länge in sichtbaren Zeichen, so zählt auch der Server.</summary>
    public static int Length(string text) => new StringInfo(text.Trim()).LengthInTextElements;
}
