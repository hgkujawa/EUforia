using System.Text.RegularExpressions;

namespace EUforia.Core;

/// <summary>
/// Adressen, mit denen Webseiten etwas in EUforia öffnen: euforia://profile/{handle}, euforia://profile/{handle}/post/{rkey}
/// und euforia://hashtag/{tag}. Sie kommen von Fremden, deshalb gilt nur, was genau so aufgebaut ist; sie zeigen nur etwas an.
/// Die Hinweise von Windows nutzen dazu euforia://notifications, euforia://chats und euforia://chat/{id}.
/// </summary>
public static partial class AppLinks
{
    public const string Scheme = "euforia";

    public const string Notifications = "euforia://notifications";
    public const string Chats = "euforia://chats";

    public enum Kind { Profile, Post, Hashtag, Notifications, Chats, Chat }

    public static string ToProfile(string did) => $"euforia://profile/{did}";

    public static string ToChat(string id) => $"euforia://chat/{id}";

    /// <summary>Aus der at-Adresse eines Beitrags; null, wenn sie etwas anderes bezeichnet.</summary>
    public static string? ToPost(string? atUri) =>
        atUri?.Split('/') is ["at:", "", var did, "app.bsky.feed.post", var key] ? $"euforia://profile/{did}/post/{key}" : null;

    public static (Kind Kind, string Value)? Parse(string? link)
    {
        if (link is null || link.Length > 1000) return null;
        if (ProfileLink().Match(link) is { Success: true } profile)
        {
            var actor = profile.Groups[1].Value;
            return profile.Groups[2].Success ? (Kind.Post, $"at://{actor}/app.bsky.feed.post/{profile.Groups[2].Value}") : (Kind.Profile, actor);
        }
        if (link.TrimEnd('/') is Notifications) return (Kind.Notifications, "");
        if (link.TrimEnd('/') is Chats) return (Kind.Chats, "");
        if (ChatLink().Match(link) is { Success: true } chat) return (Kind.Chat, chat.Groups[1].Value);
        if (TagLink().Match(link) is not { Success: true } match) return null;
        var tag = Uri.UnescapeDataString(match.Groups[1].Value);
        return tag.Length is > 0 and <= 128 && !tag.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c is '#' or '"' or ':' or '/') ? (Kind.Hashtag, tag) : null;
    }

    [GeneratedRegex(@"^euforia://profile/((?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z][a-z0-9-]{0,61}|did:(?:plc:[a-z2-7]{24}|web:[a-z0-9.-]{3,253}))(?:/post/([a-z0-9._~-]{1,64}))?/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ProfileLink();

    [GeneratedRegex(@"^euforia://hashtag/([^/?#]{1,600})/?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TagLink();

    [GeneratedRegex(@"^euforia://chat/([A-Za-z0-9_-]{1,64})/?$", RegexOptions.CultureInvariant)]
    private static partial Regex ChatLink();
}
