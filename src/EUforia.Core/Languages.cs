namespace EUforia.Core;

public sealed record PostLanguage(string Code, string Name);

public static class PostLanguages
{
    /// <summary>Auswählbare Sprachen. Weitere EU-Amtssprachen hier ergänzen.</summary>
    public static IReadOnlyList<PostLanguage> Available { get; } =
    [
        new("de", Texts.German),
        new("pl", Texts.Polish),
    ];
}

/// <summary>Angehefteter Feed mit dem Namen und Bild vom Zeitpunkt des Anheftens.</summary>
public sealed record PinnedFeed(string Uri, string Name, Uri? Avatar)
{
    /// <summary>Der Feed "For You" von foryou.club, den auch mu anheftet: Beiträge, die Leuten mit ähnlichen Likes gefallen.</summary>
    public static PinnedFeed ForYou { get; } = new("at://did:plc:3guzzweuqraryl3rdkimjamk/app.bsky.feed.generator/for-you", "For You",
        new("https://cdn.bsky.app/img/avatar/plain/did:plc:3guzzweuqraryl3rdkimjamk/bafkreiff5zhxmc7fbx3a5snadgq2zrd6eoisoq4ewroh7wnjp6sd5eejsq"));
}

public sealed record AppSettings
{
    public List<string> Languages { get; init; } = [.. PostLanguages.Available.Select(l => l.Code)];
    public bool ShowPostsWithoutLanguage { get; init; }

    /// <summary>Feeds neben "Folge ich", das immer als Erstes kommt.</summary>
    public List<PinnedFeed> Feeds { get; init; } = [PinnedFeed.ForYou];

    /// <summary>Prüft die Sprachangabe des Beitrags; "de-AT" zählt als "de".</summary>
    public bool Accepts(Post post) => post.Languages.Count == 0
        ? ShowPostsWithoutLanguage
        : post.Languages.Any(tag => Languages.Contains(tag.Split('-')[0], StringComparer.OrdinalIgnoreCase));
}
