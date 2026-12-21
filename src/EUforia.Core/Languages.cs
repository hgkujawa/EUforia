namespace EUforia.Core;

public sealed record PostLanguage(string Code, string Name);

public static class PostLanguages
{
    /// <summary>Auswählbare Sprachen. Weitere EU-Amtssprachen hier ergänzen.</summary>
    public static IReadOnlyList<PostLanguage> Available { get; } =
    [
        new("de", "Deutsch"),
        new("pl", "Polnisch (Polski)"),
    ];
}

public sealed record AppSettings
{
    public List<string> Languages { get; init; } = [.. PostLanguages.Available.Select(l => l.Code)];
    public bool ShowPostsWithoutLanguage { get; init; }

    /// <summary>Prüft die Sprachangabe des Beitrags; "de-AT" zählt als "de".</summary>
    public bool Accepts(Post post) => post.Languages.Count == 0
        ? ShowPostsWithoutLanguage
        : post.Languages.Any(tag => Languages.Contains(tag.Split('-')[0], StringComparer.OrdinalIgnoreCase));
}
