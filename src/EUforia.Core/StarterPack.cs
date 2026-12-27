using System.Text.Json;

namespace EUforia.Core;

/// <summary>Ein Startpaket: Konten, die jemand zum Folgen empfiehlt, und manchmal auch Feeds.</summary>
public sealed record StarterPack(string Uri, string Name, string Description, string ListUri, string CreatorDid, string CreatorHandle)
{
    /// <summary>Zahl der Konten; nur bei einem einzeln geladenen Paket bekannt.</summary>
    public long? Count { get; init; }
    public IReadOnlyList<FeedInfo> Feeds { get; init; } = [];

    /// <summary>Die Pakete eines Kontos (app.bsky.graph.getActorStarterPacks).</summary>
    public static IReadOnlyList<StarterPack> ParseAll(JsonElement response) =>
        [.. FeedParser.Items(response, "starterPacks").Select(TryParse).OfType<StarterPack>()];

    /// <summary>Ein Paket mit Feeds und Zahl der Konten (app.bsky.graph.getStarterPack).</summary>
    public static StarterPack? ParseOne(JsonElement response) => response.TryGetProperty("starterPack", out var pack) ? TryParse(pack) : null;

    private static StarterPack? TryParse(JsonElement pack)
    {
        if (!pack.TryGetProperty("record", out var record) || !pack.TryGetProperty("creator", out var creator)) return null;
        if (FeedParser.Str(pack, "uri") is not { } uri || FeedParser.Str(record, "list") is not { } list || FeedParser.Str(creator, "did") is not { } did) return null;
        var name = FeedParser.Str(record, "name")?.Trim();
        return new(uri, string.IsNullOrEmpty(name) ? "?" : name, (FeedParser.Str(record, "description") ?? "").Trim(), list, did, FeedParser.Str(creator, "handle") ?? "")
        {
            Count = pack.TryGetProperty("list", out var view) && view.TryGetProperty("listItemCount", out var count) && count.TryGetInt64(out var number) ? number : null,
            Feeds = FeedParser.ParseFeeds(pack),
        };
    }

    /// <summary>Wem "Allen folgen" noch folgt: nicht sich selbst, niemandem doppelt und keinem, den man blockiert oder stummgeschaltet hat.</summary>
    public static IReadOnlyList<Profile> ToFollow(IEnumerable<Profile> people, string? own) =>
        [.. people.Where(p => p.Did != own && !p.YouFollow && p.BlockUri is null && !p.IsMuted).DistinctBy(p => p.Did)];
}
