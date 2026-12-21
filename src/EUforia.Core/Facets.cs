using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace EUforia.Core;

/// <summary>Macht Webadressen und Hashtags in eigenen Texten anklickbar.</summary>
public static partial class Facets
{
    [GeneratedRegex(@"(?<=^|[\s(])(?:https?://[^\s]+|#[\p{L}\p{N}_]*\p{L}[\p{L}\p{N}_]*)")]
    private static partial Regex Pattern { get; }

    public static JsonArray Detect(string text)
    {
        var facets = new JsonArray();
        foreach (Match match in Pattern.Matches(text))
        {
            // Satzzeichen am Ende gehören zum Satz, nicht zur Adresse.
            var value = match.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')', '"', '\'');
            var isTag = value[0] == '#';
            if (!isTag && !Uri.TryCreate(value, UriKind.Absolute, out _)) continue;
            var start = Encoding.UTF8.GetByteCount(text.AsSpan(0, match.Index));
            facets.Add(new JsonObject
            {
                ["index"] = new JsonObject { ["byteStart"] = start, ["byteEnd"] = start + Encoding.UTF8.GetByteCount(value) },
                ["features"] = new JsonArray(isTag
                    ? new JsonObject { ["$type"] = "app.bsky.richtext.facet#tag", ["tag"] = value[1..] }
                    : new JsonObject { ["$type"] = "app.bsky.richtext.facet#link", ["uri"] = value }),
            });
        }
        return facets;
    }

    /// <summary>Länge in sichtbaren Zeichen, so zählt auch der Server.</summary>
    public static int Length(string text) => new StringInfo(text.Trim()).LengthInTextElements;
}
