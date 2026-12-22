using System.Text.Json;

namespace EUforia.Core;

/// <summary>Eine Nachricht in einem Chat.</summary>
public sealed record ChatMessage(string Id, string SenderDid, string Text, DateTimeOffset SentAt)
{
    /// <summary>Vom Absender gelöscht; der Dienst zeigt dann nur noch, dass hier etwas stand.</summary>
    public bool Deleted { get; init; }
}

/// <summary>Eine Unterhaltung mit einer oder mehreren Personen.</summary>
public sealed record Conversation(string Id, IReadOnlyList<Profile> Members)
{
    public ChatMessage? Last { get; init; }
    public int Unread { get; init; }
    public bool Muted { get; init; }

    /// <summary>Eine Anfrage: jemand hat geschrieben, dem man nicht folgt, und sie ist noch nicht angenommen.</summary>
    public bool IsRequest { get; init; }

    /// <summary>Die anderen Personen, ohne das eigene Konto.</summary>
    public IReadOnlyList<Profile> Others(string? ownDid) =>
        Members.Where(m => m.Did != ownDid) is var others && others.Any() ? [.. others] : Members;

    public string Title(string? ownDid) => Texts.Who([.. Others(ownDid).Select(m => m.Name)]);
}

/// <summary>Liest die Antworten des Chat-Dienstes (chat.bsky.convo.*).</summary>
public static class ChatParser
{
    public static (List<Conversation> Items, string? Cursor) ParseConversations(JsonElement response) =>
        ([.. FeedParser.Items(response, "convos").Select(ParseConversation)], FeedParser.Str(response, "cursor"));

    public static Conversation ParseConversation(JsonElement convo) =>
        new(FeedParser.Str(convo, "id") ?? "", [.. FeedParser.Items(convo, "members").Select(FeedParser.ParseProfile)])
        {
            Last = FeedParser.Prop(convo, "lastMessage") is { } last ? ParseMessage(last) : null,
            Unread = convo.TryGetProperty("unreadCount", out var unread) && unread.TryGetInt32(out var n) ? n : 0,
            Muted = convo.TryGetProperty("muted", out var muted) && muted.ValueKind == JsonValueKind.True,
            IsRequest = FeedParser.Str(convo, "status") == "request",
        };

    /// <summary>Nachrichten, neueste zuerst, wie der Dienst sie liefert.</summary>
    public static (List<ChatMessage> Items, string? Cursor) ParseMessages(JsonElement response) =>
        ([.. FeedParser.Items(response, "messages").Select(ParseMessage).OfType<ChatMessage>()], FeedParser.Str(response, "cursor"));

    public static ChatMessage? ParseMessage(JsonElement message)
    {
        var type = FeedParser.Str(message, "$type") ?? "";
        if (!type.EndsWith("#messageView", StringComparison.Ordinal) && !type.EndsWith("#deletedMessageView", StringComparison.Ordinal)) return null;
        var sender = FeedParser.Prop(message, "sender") is { } s ? FeedParser.Str(s, "did") ?? "" : "";
        var sentAt = DateTimeOffset.TryParse(FeedParser.Str(message, "sentAt"), System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var at) ? at : DateTimeOffset.MinValue;
        return new(FeedParser.Str(message, "id") ?? "", sender, FeedParser.Str(message, "text") ?? "", sentAt)
        {
            Deleted = type.EndsWith("#deletedMessageView", StringComparison.Ordinal),
        };
    }

    /// <summary>Ungelesene Nachrichten in angenommenen, nicht stummgeschalteten Chats; Anfragen zählen als eine.</summary>
    public static int UnreadCount(IEnumerable<Conversation> conversations) =>
        conversations.Where(c => !c.Muted).Sum(c => c.IsRequest ? (c.Unread > 0 ? 1 : 0) : c.Unread);
}

/// <summary>Neue Angaben für das eigene Profil.</summary>
public sealed record ProfileEdit(string Name, string Description, string Pronouns, ImageChange? Avatar, ImageChange? Banner)
{
    /// <summary>Die Links in der gewünschten Reihenfolge; null heißt unverändert.</summary>
    public IReadOnlyList<LinkEdit>? Links { get; init; }
}

/// <summary>Ein Profil-Link beim Bearbeiten; Uri und Cid hat er, sobald er gespeichert ist.</summary>
public sealed record LinkEdit(string Url, string Title)
{
    public string? Uri { get; init; }
    public string? Cid { get; init; }
    public string? CreatedAt { get; init; }
    public System.Text.Json.Nodes.JsonObject? Icon { get; init; }
}

public static class ProfileLinks
{
    /// <summary>Höchstens so viele Links zeigt ein Profil.</summary>
    public const int Max = 10;

    /// <summary>Höchstens so viele Schriftzeichen hat ein Linktitel.</summary>
    public const int MaxTitle = 40;

    /// <summary>Macht aus einer Eingabe wie "example.org" eine https-Adresse; null, wenn es keine gültige Webadresse ist.</summary>
    public static string? Normalize(string input)
    {
        var text = input.Trim();
        if (text.Length == 0) return null;
        if (!text.Contains("://", StringComparison.Ordinal)) text = "https://" + text;
        if (!System.Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme != System.Uri.UriSchemeHttps || !uri.Host.Contains('.')) return null;
        return uri.AbsoluteUri;
    }
}

/// <summary>Bild oder Banner: neu setzen oder entfernen; null heißt unverändert.</summary>
public abstract record ImageChange
{
    public sealed record Replace(byte[] Data, string MimeType) : ImageChange;
    public sealed record Remove : ImageChange;
}
