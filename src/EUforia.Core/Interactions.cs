using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace EUforia.Core;

/// <summary>Eine eigene Liste von Konten, etwa um nur ihnen Kommentare zu erlauben.</summary>
public sealed record UserList(string Uri, string Name);

/// <summary>
/// Wer einen Beitrag kommentieren und zitieren darf. Bluesky speichert das neben dem Beitrag
/// in einem threadgate (Kommentare) und einem postgate (Zitate), beide mit dem Schlüssel des Beitrags.
/// </summary>
public sealed record InteractionSettings
{
    /// <summary>Alle dürfen kommentieren; dann gelten die einzelnen Gruppen nicht.</summary>
    public bool Anyone { get; init; } = true;
    public bool Followers { get; init; }
    public bool Following { get; init; }
    public bool Mentioned { get; init; }
    public List<UserList> Lists { get; init; } = [];
    public bool AllowQuotes { get; init; } = true;

    /// <summary>Niemand darf kommentieren: weder alle noch eine Gruppe.</summary>
    [JsonIgnore]
    public bool Nobody => !Anyone && !Followers && !Following && !Mentioned && Lists.Count == 0;

    [JsonIgnore]
    public string Summary => Anyone ? Texts.AnyoneCanComment : Nobody ? Texts.NobodyCanComment : Texts.SomeCanComment;

    /// <summary>Der threadgate für einen neuen Beitrag, null wenn alle kommentieren dürfen.</summary>
    public JsonObject? Threadgate(string postUri)
    {
        if (Anyone) return null;
        var allow = new JsonArray();
        if (Mentioned) allow.Add(Rule("mentionRule"));
        if (Followers) allow.Add(Rule("followerRule"));
        if (Following) allow.Add(Rule("followingRule"));
        foreach (var list in Lists) allow.Add(new JsonObject { ["$type"] = "app.bsky.feed.threadgate#listRule", ["list"] = list.Uri });
        return new() { ["post"] = postUri, ["allow"] = allow };
    }

    /// <summary>Der postgate für einen neuen Beitrag, null wenn Zitieren erlaubt ist.</summary>
    public JsonObject? Postgate(string postUri) => AllowQuotes ? null : new()
    {
        ["post"] = postUri,
        ["embeddingRules"] = new JsonArray(new JsonObject { ["$type"] = "app.bsky.feed.postgate#disableRule" }),
    };

    private static JsonObject Rule(string name) => new() { ["$type"] = $"app.bsky.feed.threadgate#{name}" };

    /// <summary>Die Listen aus app.bsky.graph.getLists.</summary>
    public static List<UserList> ParseLists(JsonElement root) =>
        root.TryGetProperty("lists", out var lists) && lists.ValueKind == JsonValueKind.Array
            ? [.. lists.EnumerateArray()
                .Where(l => l.TryGetProperty("uri", out var u) && u.ValueKind == JsonValueKind.String)
                .Select(l => new UserList(l.GetProperty("uri").GetString()!,
                    l.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } name ? name : "?"))]
            : [];
}
