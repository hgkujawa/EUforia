using EUforia.Core;

namespace EUforia;

/// <summary>Meldet Neues über Windows, solange man nicht gerade in EUforia ist.</summary>
internal static class Notifier
{
    // Der Stand beim letzten Nachsehen. Was schon beim Start ungelesen war, zeigen nur die Zahlen im Menü.
    private static string? account;
    private static DateTimeOffset? postsSeen, chatsSeen;
    private static int postCount, chatCount;

    public static Task CheckPostsAsync(int unread) => CheckAsync(App.Store.Settings.NotifyPosts, unread, false);

    public static Task CheckChatsAsync(int unread) => CheckAsync(App.Store.Settings.NotifyChats, unread, true);

    private static async Task CheckAsync(bool enabled, int unread, bool chats)
    {
        var did = Source.CurrentDid;
        if (did != account) (account, postsSeen, chatsSeen) = (did, null, null);
        ref var seenField = ref chats ? ref chatsSeen : ref postsSeen;
        if (!enabled || did is null) { seenField = null; return; }
        var seen = seenField;
        if (seen is not null && unread == (chats ? chatCount : postCount)) return;
        if (seen is not null && unread == 0) { Count(); return; }

        List<Alert> alerts;
        DateTimeOffset newest;
        if (chats)
        {
            var items = (await ChatSource.ConversationsAsync(false, null, default)).Items;
            newest = items.Select(c => c.Last?.SentAt ?? default).DefaultIfEmpty().Max();
            alerts = Alerts.ForChats(items, did, seen ?? newest);
        }
        else
        {
            var items = (await Source.NotificationsAsync(null, false, default)).Items;
            newest = items.Select(n => n.At).DefaultIfEmpty().Max();
            alerts = Alerts.ForNotifications(items, seen ?? newest);
        }
        // Inzwischen das Konto gewechselt, oder eine zweite Abfrage war schneller.
        if (account != did || (chats ? chatsSeen : postsSeen) != seen) return;
        if (chats) chatsSeen = newest; else postsSeen = newest;
        // Erst jetzt: Nach einem Fehler sieht die nächste Runde noch einmal nach.
        Count();
        if (App.IsActive) return;
        foreach (var alert in Enumerable.Reverse(alerts)) Show(alert);

        void Count() { if (chats) chatCount = unread; else postCount = unread; }
    }

    /// <summary>Entfernt erledigte Hinweise aus der Mitteilungszentrale.</summary>
    public static void Clear(string group)
    {
#if STORE
        try { Windows.UI.Notifications.ToastNotificationManager.History.RemoveGroup(group); }
        catch (Exception) { }
#endif
    }

    public static void Show(Alert alert)
    {
#if STORE
        // Der Klick startet EUforia mit der Adresse; läuft es schon, zeigt das offene Fenster sie an, siehe SingleInstance.
        try
        {
            var text = new System.Xml.Linq.XElement("binding", new System.Xml.Linq.XAttribute("template", "ToastGeneric"),
                new System.Xml.Linq.XElement("text", Clean(alert.Title)), new System.Xml.Linq.XElement("text", Clean(alert.Text)));
            if (alert.Picture is { } picture)
                text.Add(new System.Xml.Linq.XElement("image", new System.Xml.Linq.XAttribute("placement", "appLogoOverride"),
                    new System.Xml.Linq.XAttribute("hint-crop", "circle"), new System.Xml.Linq.XAttribute("src", picture.AbsoluteUri)));
            var xml = new Windows.Data.Xml.Dom.XmlDocument();
            xml.LoadXml(new System.Xml.Linq.XElement("toast", new System.Xml.Linq.XAttribute("activationType", "protocol"),
                new System.Xml.Linq.XAttribute("launch", alert.Link), new System.Xml.Linq.XElement("visual", text)).ToString(System.Xml.Linq.SaveOptions.DisableFormatting));
            var toast = new Windows.UI.Notifications.ToastNotification(xml) { Group = alert.Group };
            // Je Chat bleibt nur der letzte Hinweis stehen.
            if (alert.Group == Alerts.Chats) toast.Tag = alert.Link[^Math.Min(alert.Link.Length, 60)..];
            Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier().Show(toast);
        }
        // In Windows abgeschaltet oder nicht verfügbar: Die Zahlen im Menü gibt es trotzdem.
        catch (Exception) { }
#else
        TrayIcon.Balloon(alert.Title, alert.Text, () => App.OpenFromOutside(alert.Link));
#endif
    }

#if STORE
    // Steuerzeichen sind in XML nicht erlaubt.
    private static string Clean(string text) =>
        string.Concat(text.EnumerateRunes().Where(r => r.Value is '\n' or '\t' || !System.Text.Rune.IsControl(r)).Where(r => r.Value is not (0xFFFE or 0xFFFF)));
#endif
}
