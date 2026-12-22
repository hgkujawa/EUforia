using EUforia.Core;

namespace EUforia;

/// <summary>Woher die Chats kommen: vom Chat-Dienst des Kontos oder im Demo-Modus aus erfundenen Unterhaltungen.</summary>
public static class ChatSource
{
    /// <summary>Wie oft ein offener Chat nach neuen Nachrichten fragt.</summary>
    public static readonly TimeSpan OpenChatInterval = TimeSpan.FromSeconds(5);

    public static Task<(List<Conversation> Items, string? Cursor)> ConversationsAsync(bool requests, string? cursor, CancellationToken ct) =>
        Source.Demo ? Task.FromResult((DemoChat.Conversations(requests), (string?)null)) : App.Account.GetConversationsAsync(requests, cursor, ct);

    public static Task<int> UnreadAsync(CancellationToken ct) =>
        Source.Demo ? Task.FromResult(DemoChat.Unread) : App.Account.GetUnreadMessagesAsync(ct);

    public static Task<Conversation> ConversationAsync(string id, CancellationToken ct) =>
        Source.Demo ? Task.FromResult(DemoChat.Find(id)) : App.Account.GetConversationAsync(id, ct);

    public static Task<Conversation> ConversationWithAsync(string did, CancellationToken ct) =>
        Source.Demo ? Task.FromResult(DemoChat.With(did)) : App.Account.GetConversationWithAsync(did, ct);

    public static Task<bool> CanMessageAsync(string did, CancellationToken ct) =>
        Source.Demo ? Task.FromResult(true) : App.Account.CanMessageAsync(did, ct);

    public static Task<(List<ChatMessage> Items, string? Cursor)> MessagesAsync(string id, string? cursor, CancellationToken ct) =>
        Source.Demo ? Task.FromResult((DemoChat.Messages(id), (string?)null)) : App.Account.GetMessagesAsync(id, cursor, ct);

    public static Task<ChatMessage?> SendAsync(string id, string text) =>
        Source.Demo ? Task.FromResult<ChatMessage?>(DemoChat.Send(id, text)) : App.Account.SendMessageAsync(id, text);

    public static Task MarkReadAsync(string id) => Source.Demo ? DemoChat.Do(() => DemoChat.MarkRead(id)) : App.Account.MarkReadAsync(id);

    public static Task AcceptAsync(string id) => Source.Demo ? DemoChat.Do(() => DemoChat.Accept(id)) : App.Account.AcceptAsync(id);

    public static Task LeaveAsync(string id) => Source.Demo ? DemoChat.Do(() => DemoChat.Leave(id)) : App.Account.LeaveAsync(id);

    public static Task MuteAsync(string id, bool mute) => Source.Demo ? DemoChat.Do(() => DemoChat.Mute(id, mute)) : App.Account.MuteConversationAsync(id, mute);

    public static Task DeleteAsync(string id, string messageId) =>
        Source.Demo ? DemoChat.Do(() => DemoChat.Delete(id, messageId)) : App.Account.DeleteMessageAsync(id, messageId);
}

/// <summary>Erfundene Chats für den Demo-Modus und Screenshots, nur im Speicher.</summary>
internal static class DemoChat
{
    private static readonly Profile Me = new("Anna Kowalska", "anna.rentenbaer.de", null) { Did = Source.DemoSession.Did };

    private static readonly List<(Conversation Convo, List<ChatMessage> Messages)> chats = Create();

    private static List<(Conversation, List<ChatMessage>)> Create()
    {
        Profile P(string name, string handle) => new(name, handle, null) { Did = "did:plc:demo" + handle.Split('.')[0] };
        var now = DateTimeOffset.UtcNow;
        (Conversation, List<ChatMessage>) Chat(string id, Profile other, int unread, bool request, params (bool Mine, string Text, int MinutesAgo)[] lines)
        {
            var messages = lines.Select((l, i) => new ChatMessage($"{id}-{i}", l.Mine ? Me.Did : other.Did, l.Text, now.AddMinutes(-l.MinutesAgo))).Reverse().ToList();
            return (new Conversation(id, [Me, other]) { Last = messages[0], Unread = unread, IsRequest = request }, messages);
        }
        var (tomek, marta, jonas) = (P("Tomasz Wiśniewski", "tomek.rentenbaer.de"), P("Marta Zielińska", "marta.rentenbaer.de"), P("Jonas Weber", "jonas.rentenbaer.de"));
        return Texts.Language switch
        {
            "de" =>
            [
                Chat("c1", tomek, 2, false, (true, "Hast du die Fotos aus Łeba schon gesehen?", 95), (false, "Ja, wunderschön! Der Sonnenuntergang ist der Hammer.", 40), (false, "Fahren wir im Sommer zusammen hin?", 12)),
                Chat("c2", marta, 0, false, (false, "Danke für den Tipp mit EUforia 🙂", 300), (true, "Gern! Schreib mir, wenn du Fragen hast.", 280)),
                Chat("c3", jonas, 1, true, (false, "Hallo Anna, darf ich dein Foto vom Hafen in unserem Vereinsblatt zeigen?", 30)),
            ],
            "en" =>
            [
                Chat("c1", tomek, 2, false, (true, "Have you seen the photos from Łeba yet?", 95), (false, "Yes, beautiful! That sunset is amazing.", 40), (false, "Shall we go there together in the summer?", 12)),
                Chat("c2", marta, 0, false, (false, "Thanks for the EUforia tip 🙂", 300), (true, "You're welcome! Message me if you have questions.", 280)),
                Chat("c3", jonas, 1, true, (false, "Hi Anna, may I use your harbour photo in our club newsletter?", 30)),
            ],
            _ =>
            [
                Chat("c1", tomek, 2, false, (true, "Widziałeś już zdjęcia z Łeby?", 95), (false, "Tak, przepiękne! Ten zachód słońca jest niesamowity.", 40), (false, "Jedziemy tam razem latem?", 12)),
                Chat("c2", marta, 0, false, (false, "Dzięki za polecenie EUforii 🙂", 300), (true, "Proszę bardzo! Pisz, jeśli masz pytania.", 280)),
                Chat("c3", jonas, 1, true, (false, "Cześć Anno, czy mogę pokazać Twoje zdjęcie portu w naszej gazetce klubowej?", 30)),
            ],
        };
    }

    public static Task Do(Action action) { action(); return Task.CompletedTask; }

    public static List<Conversation> Conversations(bool requests) =>
        [.. chats.Select(c => c.Convo).Where(c => c.IsRequest == requests).OrderByDescending(c => c.Last?.SentAt)];

    public static int Unread => ChatParser.UnreadCount(chats.Select(c => c.Convo));

    public static Conversation Find(string id) => chats.First(c => c.Convo.Id == id).Convo;

    public static Conversation With(string did) =>
        chats.Select(c => c.Convo).FirstOrDefault(c => c.Members.Any(m => m.Did == did)) ?? Add(did);

    private static Conversation Add(string did)
    {
        var convo = new Conversation("c" + (chats.Count + 1), [Me, new(did, did, null) { Did = did }]);
        chats.Add((convo, []));
        return convo;
    }

    public static List<ChatMessage> Messages(string id) => [.. chats.First(c => c.Convo.Id == id).Messages];

    public static ChatMessage Send(string id, string text)
    {
        var index = chats.FindIndex(c => c.Convo.Id == id);
        var message = new ChatMessage(Guid.NewGuid().ToString(), Me.Did, text, DateTimeOffset.UtcNow);
        chats[index].Messages.Insert(0, message);
        Update(id, c => c with { Last = message, IsRequest = false });
        return message;
    }

    public static void MarkRead(string id) => Update(id, c => c with { Unread = 0 });

    public static void Accept(string id) => Update(id, c => c with { IsRequest = false });

    public static void Mute(string id, bool mute) => Update(id, c => c with { Muted = mute });

    public static void Leave(string id) => chats.RemoveAll(c => c.Convo.Id == id);

    public static void Delete(string id, string messageId) => chats.First(c => c.Convo.Id == id).Messages.RemoveAll(m => m.Id == messageId);

    private static void Update(string id, Func<Conversation, Conversation> change)
    {
        var index = chats.FindIndex(c => c.Convo.Id == id);
        if (index >= 0) chats[index] = (change(chats[index].Convo), chats[index].Messages);
    }
}
