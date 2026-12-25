namespace EUforia.Core;

/// <summary>Ein Hinweis von Windows. Ein Klick öffnet Link, siehe AppLinks; Group fasst zusammen, was gemeinsam verschwindet.</summary>
public sealed record Alert(string Title, string Text, string Link, string Group)
{
    public Uri? Picture { get; init; }
}

/// <summary>Macht aus neuen Mitteilungen und Chatnachrichten Hinweise für Windows.</summary>
public static class Alerts
{
    public const string Posts = "posts";
    public const string Chats = "chats";

    // Mehr auf einmal wären lästig, dann genügt die Zahl.
    private const int Max = 3;

    /// <summary>Hinweise zu allem, was nach since kam und noch nicht gelesen ist.</summary>
    public static List<Alert> ForNotifications(IEnumerable<Notification> items, DateTimeOffset since)
    {
        // Von zusammengefassten Mitteilungen zählen nur die Personen, die neu dazugekommen sind.
        var fresh = items.Where(n => !n.IsRead && n.At > since)
            .Select(n => n with { Authors = [.. n.Authors.Where(a => a.At > since)] }).Where(n => n.Authors.Count > 0).ToList();
        if (fresh.Count > Max) return [new(Texts.Notifications, Texts.UnreadNotifications(fresh.Count), AppLinks.Notifications, Posts)];
        return [.. fresh.Select(n =>
        {
            var what = Texts.NotificationText(n.Reason, n.Authors.Count > 1);
            return new Alert(Texts.Who([.. n.Authors.Select(a => a.Name)]), n.Text.Length > 0 ? $"{what}:\n{n.Text}" : what,
                AppLinks.ToPost(n.PostUri ?? n.SubjectUri) ?? (n.Reason == "follow" ? AppLinks.ToProfile(n.Authors[0].Did) : AppLinks.Notifications), Posts)
            { Picture = n.Authors[0].Avatar };
        })];
    }

    /// <summary>Je Chat ein Hinweis mit der letzten Nachricht; eigene, stummgeschaltete und gelesene bleiben still.</summary>
    public static List<Alert> ForChats(IEnumerable<Conversation> chats, string? ownDid, DateTimeOffset since)
    {
        var fresh = chats.Where(c => c is { Muted: false, Unread: > 0, Last.Deleted: false } && c.Last.SentAt > since && c.Last.SenderDid != ownDid).ToList();
        if (fresh.Count > Max) return [new(Texts.Chats, Texts.UnreadChats(fresh.Sum(c => c.Unread)), AppLinks.Chats, Chats)];
        return [.. fresh.Select(c =>
        {
            var sender = c.Members.FirstOrDefault(m => m.Did == c.Last!.SenderDid);
            // In Gruppen steht dabei, wer schreibt.
            var text = c.Members.Count > 2 && sender is not null ? $"{sender.Name}: {c.Last!.Text}" : c.Last!.Text;
            return new Alert(c.Title(ownDid), text, AppLinks.ToChat(c.Id), Chats) { Picture = sender?.Avatar };
        })];
    }
}
