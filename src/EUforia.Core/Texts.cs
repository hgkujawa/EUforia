using System.Globalization;

namespace EUforia.Core;

/// <summary>
/// Alle sichtbaren Texte der App auf Polnisch, Deutsch und Englisch. Texte stehen nur hier und nie direkt in Oberfläche oder Logik.
/// Die Sprache wird beim Start festgelegt (Use); ein Wechsel gilt nach einem Neustart.
/// </summary>
public static class Texts
{
    /// <summary>Die Sprachen der Oberfläche, jeweils in ihrer eigenen Sprache benannt.</summary>
    public static IReadOnlyList<(string Code, string Name)> UiLanguages { get; } = [("pl", "Polski"), ("de", "Deutsch"), ("en", "English")];

    public static string Language { get; private set; } = "pl";
    public static CultureInfo Culture { get; private set; } = CultureInfo.GetCultureInfo("pl-PL");

    /// <summary>Legt die Sprache fest; unbekannte Codes ergeben Polnisch.</summary>
    public static void Use(string? code)
    {
        Language = code is "de" or "en" ? code : "pl";
        Culture = CultureInfo.GetCultureInfo(Language switch { "de" => "de-DE", "en" => "en-GB", _ => "pl-PL" });
    }

    internal static string L(string pl, string de, string en) => Language switch { "de" => de, "en" => en, _ => pl };

    // Menü und Seiten
    public static string Menu => L("Menu", "Menü", "Menu");
    public static string Home => L("Strona główna", "Startseite", "Home");
    public static string Explore => L("Odkrywaj", "Entdecken", "Explore");
    public static string Search => L("Szukaj", "Suchen", "Search");
    public static string Profile => L("Profil", "Profil", "Profile");
    public static string Settings => L("Ustawienia", "Einstellungen", "Settings");
    public static string Refresh => L("Odśwież", "Aktualisieren", "Refresh");
    public static string NewPosts => L("Nowe wpisy", "Neue Beiträge", "New posts");
    public static string RefreshHint => L("Odśwież (F5)", "Aktualisieren (F5)", "Refresh (F5)");

    // Startseite
    public static string WelcomeTitle => L("Witaj w EUforii", "Willkommen bei EUforia", "Welcome to EUforia");
    public static string WelcomeText => L("Zaloguj się kontem Eurosky lub Bluesky, aby czytać swoją oś czasu.",
        "Melde dich mit deinem Eurosky- oder Bluesky-Konto an, um deine Timeline zu lesen.",
        "Sign in with your Eurosky or Bluesky account to read your timeline.");
    public static string WelcomeAgain => L("EUforia ma nowe funkcje i potrzebuje na nie Twojej zgody. Zaloguj się jeszcze raz.",
        "EUforia hat neue Funktionen und braucht dafür deine Zustimmung. Bitte melde dich noch einmal an.",
        "EUforia has new features and needs your permission for them. Please sign in again.");
    public static string GoToSignIn => L("Przejdź do logowania", "Zur Anmeldung", "Go to sign-in");

    public static string QuoteOfTheDay => L("Myśl dnia", "Gedanke des Tages", "Thought of the day");

    // Feeds
    public static string Following => L("Obserwowani", "Folge ich", "Following");
    public static string Feeds => L("Kanały", "Feeds", "Feeds");
    public static string PinnedFeeds => L("Przypięte kanały", "Angeheftete Feeds", "Pinned feeds");
    public static string FindFeeds => L("Odkryj nowe kanały", "Neue Feeds entdecken", "Discover new feeds");
    public static string FindFeedsHint => L("Szukaj kanałów", "Feeds suchen", "Search feeds");
    public static string FeedsInfo => L("Kanał to lista wpisów, którą według własnych reguł układa jego autor. Przypięte kanały są na stronie głównej. Twój wybór dotyczy tylko EUforii.",
        "Ein Feed ist eine Liste von Beiträgen, die sein Autor nach eigenen Regeln zusammenstellt. Angeheftete Feeds stehen auf der Startseite. Deine Auswahl gilt nur in EUforia.",
        "A feed is a list of posts its author puts together by their own rules. Pinned feeds appear on the home page. Your choice only applies in EUforia.");
    public static string FollowingInfo => L("Wpisy osób, które obserwujesz. Zawsze na pierwszym miejscu.",
        "Beiträge der Leute, denen du folgst. Immer an erster Stelle.", "Posts from people you follow. Always first.");
    public static string Feed => L("Kanał", "Feed", "Feed");
    public static string FeedBy(string handle) => L($"Autor: @{handle}", $"Von @{handle}", $"By @{handle}");
    public static string Pin => L("Przypnij", "Anheften", "Pin");
    public static string Unpin => L("Odepnij", "Lösen", "Unpin");
    public static string PinFeed(string name) => L($"Przypnij kanał: {name}", $"Feed anheften: {name}", $"Pin feed: {name}");
    public static string UnpinFeed(string name) => L($"Odepnij kanał: {name}", $"Feed lösen: {name}", $"Unpin feed: {name}");
    public static string NoFeeds => L("Nie znaleziono kanałów.", "Keine Feeds gefunden.", "No feeds found.");

    // Beiträge
    public static string LoadMore => L("Wczytaj więcej", "Mehr laden", "Load more");
    public static string NoPosts => L("Nie znaleziono pasujących wpisów.", "Keine passenden Beiträge gefunden.", "No matching posts found.");
    public static string NoPostsYet => L("Na razie nie znaleziono pasujących wpisów.", "Bisher keine passenden Beiträge gefunden.", "No matching posts found yet.");
    public static string EndOfList => L("To już wszystko.", "Das war alles.", "That's everything.");
    public static string HiddenByFilter(int count) => L($"Ukryte przez filtr języka: {count}.", $"Vom Sprachfilter ausgeblendet: {count}.", $"Hidden by the language filter: {count}.");
    public static string RepostedBy(string name) => L($"Podane dalej przez: {name}", $"Geteilt von {name}", $"Reposted by {name}");
    public static string ReplyTo(string name) => L($"W odpowiedzi do: {name}", $"Antwort an {name}", $"Reply to {name}");
    public static string OpenInBrowser => L("otwórz w przeglądarce", "im Browser öffnen", "open in browser");
    public static string SensitiveMedia => L("Ukryto wrażliwe multimedia", "Heikle Medien ausgeblendet", "Sensitive media hidden");
    public static string FullScreen => L("Pełny ekran", "Vollbild", "Full screen");
    public static string ExitFullScreen => L("Zamknij pełny ekran", "Vollbild beenden", "Exit full screen");
    public static string PlayVideo => L("Odtwórz wideo", "Video abspielen", "Play video");
    public static string VideoPlayFailed => L("Nie udało się odtworzyć wideo.", "Das Video lässt sich nicht abspielen.", "The video can't be played.");
    public static string VideoInBrowser => L("Wideo: otwórz w przeglądarce, aby odtworzyć", "Video: zum Abspielen im Browser öffnen", "Video: open in browser to play");
    public static string ImageWithoutDescription => L("Obraz bez opisu", "Bild ohne Beschreibung", "Image without description");
    public static string Close => L("Zamknij", "Schließen", "Close");
    public static string CloseHint => L("Zamknij (Esc)", "Schließen (Esc)", "Close (Esc)");
    public static string ProfileUnavailable => L("Nie udało się wczytać profilu.", "Das Profil konnte nicht geladen werden.", "The profile could not be loaded.");
    public static string Now => L("teraz", "jetzt", "now");
    public static string Minutes(int count) => L($"{count} min", $"{count} Min.", $"{count} min");
    public static string Hours(int count) => L($"{count} godz.", $"{count} Std.", $"{count} h");
    public static string Days(int count) => L(count == 1 ? "1 dzień" : $"{count} dni", count == 1 ? "1 Tag" : $"{count} Tage", count == 1 ? "1 day" : $"{count} days");
    public static string Months(int count) => L($"{count} mies.", count == 1 ? "1 Monat" : $"{count} Monate", count == 1 ? "1 month" : $"{count} months");
    public static string Years(int count) => L(
        count == 1 ? "1 rok" : count % 10 is >= 2 and <= 4 && count % 100 is < 12 or > 14 ? $"{count} lata" : $"{count} lat",
        count == 1 ? "1 Jahr" : $"{count} Jahre", count == 1 ? "1 year" : $"{count} years");

    /// <summary>Wie alt etwas ist. Ab einem Tag wahlweise das Datum.</summary>
    public static string Age(DateTimeOffset time, DateTimeOffset now, bool dates) => (now - time) switch
    {
        { TotalMinutes: < 1 } => Now,
        { TotalHours: < 1 } span => Minutes((int)span.TotalMinutes),
        { TotalDays: < 1 } span => Hours((int)span.TotalHours),
        _ when dates => time.ToLocalTime().ToString("d", Culture),
        { TotalDays: < 30 } span => Days((int)span.TotalDays),
        { TotalDays: < 365 } span => Months(Math.Clamp((int)(span.TotalDays / 30.4), 1, 11)),
        var span => Years(Math.Max(1, (int)(span.TotalDays / 365.25))),
    };

    public static string PostAge => L("Wiek wpisów", "Alter der Beiträge", "Age of posts");
    public static string AgeRelative => L("Jak dawno temu, na przykład „3 dni”", "Wie lange her, zum Beispiel „3 Tage“", "How long ago, for example “3 days”");
    public static string AgeDate => L("Data, na przykład „20.12.2026”", "Datum, zum Beispiel „20.12.2026“", "Date, for example “20/12/2026”");
    public static string MuteVideo => L("Wycisz filmy", "Videos stummschalten", "Mute videos");
    public static string UnmuteVideo => L("Włącz dźwięk", "Ton einschalten", "Turn sound on");

    // Neuer Beitrag
    public static string NewPost => L("Nowy wpis", "Neuer Beitrag", "New post");
    public static string WhatsUp => L("Co leży Ci na sercu?", "Was gibt's Neues?", "What's up?");
    public static string Discard => L("Odrzuć", "Verwerfen", "Discard");
    public static string DiscardQuestion => L("Odrzucić ten wpis? Tekst nie zostanie zapisany.", "Diesen Beitrag verwerfen? Der Text wird nicht gespeichert.", "Discard this post? The text will not be saved.");
    public static string SaveDraftQuestion => L("Zapisać ten wpis jako szkic, aby dokończyć go później?", "Diesen Beitrag als Entwurf speichern, um ihn später fertigzuschreiben?", "Save this post as a draft to finish it later?");
    public static string SaveDraftMediaNote => L("Zdjęcia i wideo nie są zapisywane w szkicu.", "Bilder und Videos werden im Entwurf nicht gespeichert.", "Images and videos are not saved in the draft.");
    public static string RemoveLinkCard => L("Usuń podgląd linku", "Linkvorschau entfernen", "Remove link preview");
    public static string SaveDraft => L("Zapisz szkic", "Entwurf speichern", "Save draft");
    public static string Drafts => L("Szkice", "Entwürfe", "Drafts");
    public static string DraftsCount(int count) => L($"Szkice ({count})", $"Entwürfe ({count})", $"Drafts ({count})");
    public static string DeleteAllDrafts => L("Usuń wszystkie szkice", "Alle Entwürfe löschen", "Delete all drafts");
    public static string DraftSaved => L("Szkic został zapisany.", "Der Entwurf wurde gespeichert.", "The draft was saved.");
    public static string AddImage => L("Dodaj zdjęcia lub PDF", "Bilder oder PDF hinzufügen", "Add images or a PDF");
    public static string RemoveImage => L("Usuń zdjęcie", "Bild entfernen", "Remove image");
    public static string AltText => "ALT";
    public static string AltTextTitle => L("Tekst alternatywny", "Alternativtext", "Alt text");
    public static string AltTextHint => L("Opisz obraz dla osób, które go nie widzą.", "Beschreibe das Bild für Menschen, die es nicht sehen können.", "Describe the image for people who can't see it.");
    public static string ImageUnreadable => L("Nie można przygotować tego obrazu.", "Dieses Bild lässt sich nicht vorbereiten.", "This image can't be prepared.");
    public static string AddImagePaste => L("Dodaj zdjęcia lub strony PDF (albo wklej: Ctrl+V)", "Bilder oder PDF-Seiten hinzufügen (oder einfügen: Strg+V)", "Add images or PDF pages (or paste: Ctrl+V)");
    public static string PdfLocked => L("Ten plik PDF jest chroniony hasłem.", "Diese PDF-Datei ist mit einem Passwort geschützt.", "This PDF is protected with a password.");
    public static string PdfUnreadable => L("Nie można otworzyć tego pliku PDF.", "Diese PDF-Datei lässt sich nicht öffnen.", "This PDF can't be opened.");
    /// <summary>Alternativtext, bis man einen besseren schreibt.</summary>
    public static string PdfPage(int page, int count) => L($"Strona {page} z {count} dokumentu PDF", $"Seite {page} von {count} eines PDF-Dokuments", $"Page {page} of {count} of a PDF document");
    public static string PasteImage => L("Wklej zdjęcie", "Bild einfügen", "Paste image");
    public static string EnlargeImage => L("Powiększ zdjęcie", "Bild groß ansehen", "View image larger");
    public static string DropHere => L("Dodaj do wpisu", "Zum Beitrag hinzufügen", "Add to post");
    public static string DropUnsupported => L("Tego pliku nie można dodać. Możliwe są zdjęcia, PDF albo wideo.", "Diese Datei lässt sich nicht hinzufügen. Möglich sind Bilder, PDF oder ein Video.", "This file can't be added. Images, PDF or a video are possible.");
    public static string ImagesOrVideo => L("Wpis może zawierać zdjęcia albo jedno wideo.", "Ein Beitrag kann entweder Bilder oder ein Video enthalten.", "A post can contain either images or one video.");
    public static string NoImageToPaste => L("W schowku nie ma zdjęcia.", "In der Zwischenablage ist kein Bild.", "There is no image on the clipboard.");
    public static string ImagesMax => L("Można dodać najwyżej 10 zdjęć.", "Es sind höchstens 10 Bilder möglich.", "You can add at most 10 images.");
    public static string Preparing => L("Przygotowuję zdjęcia…", "Bilder werden vorbereitet…", "Preparing images…");
    public static string VideoSoon => L("Dodaj wideo (wkrótce)", "Video hinzufügen (bald)", "Add video (soon)");
    public static string Appearance => L("Wygląd i język", "Darstellung und Sprache", "Appearance and language");
    public static string Theme => L("Motyw", "Design", "Theme");
    public static string LikeWindows => L("Jak w systemie Windows", "Wie in Windows", "Same as Windows");
    public static string ThemeLight => L("Jasny", "Hell", "Light");
    public static string ThemeDark => L("Ciemny", "Dunkel", "Dark");
    public static string ThemeBlack => L("Czarny", "Schwarz", "Black");
    public static string AccentColor => L("Kolor akcentu", "Akzentfarbe", "Accent colour");
    public static string UiLanguage => L("Język aplikacji", "Sprache der App", "App language");
    public static string RestartNeeded => L("Zmiany będą widoczne po ponownym uruchomieniu EUforii.", "Die Änderungen sind nach einem Neustart von EUforia zu sehen.", "The changes take effect after EUforia restarts.");
    public static string RestartNow => L("Uruchom ponownie", "Neu starten", "Restart now");

    public static string Notifications => L("Powiadomienia", "Mitteilungen", "Notifications");
    public static string AllNotifications => L("Wszystkie", "Alle", "All");
    public static string MentionsOnly => L("Wzmianki", "Erwähnungen", "Mentions");
    public static string NoNotifications => L("Nie masz jeszcze powiadomień.", "Du hast noch keine Mitteilungen.", "You don't have any notifications yet.");
    public static string SignInForNotifications => L("Zaloguj się, aby zobaczyć powiadomienia.", "Melde dich an, um deine Mitteilungen zu sehen.", "Sign in to see your notifications.");
    public static string UnreadNotifications(int count) => L($"Powiadomienia: {count} nowych", $"Mitteilungen: {count} neu", $"Notifications: {count} new");

    /// <summary>Wer etwas getan hat: "Anna", "Anna i Jan", "Anna i 3 inne osoby".</summary>
    public static string Who(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => L($"{names[0]} i {names[1]}", $"{names[0]} und {names[1]}", $"{names[0]} and {names[1]}"),
        _ => L($"{names[0]} i {Others(names.Count - 1)}", $"{names[0]} und {Others(names.Count - 1)}", $"{names[0]} and {Others(names.Count - 1)}"),
    };

    private static string Others(int n) => Language switch
    {
        "de" => n == 1 ? "1 weitere Person" : $"{n} weitere Personen",
        "en" => n == 1 ? "1 other" : $"{n} others",
        _ => n == 1 ? "1 inna osoba" : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? $"{n} inne osoby" : $"{n} innych osób",
    };

    /// <summary>Was geschehen ist, nach dem Namen; many für mehrere Personen.</summary>
    public static string NotificationText(string reason, bool many) => Language switch
    {
        "de" => reason switch
        {
            "like" => "gefällt dein Beitrag",
            "repost" => many ? "haben deinen Beitrag geteilt" : "hat deinen Beitrag geteilt",
            "like-via-repost" => "gefällt ein Beitrag, den du geteilt hast",
            "repost-via-repost" => many ? "haben einen Beitrag geteilt, den du geteilt hast" : "hat einen Beitrag geteilt, den du geteilt hast",
            "follow" => many ? "folgen dir jetzt" : "folgt dir jetzt",
            "reply" => "hat auf deinen Beitrag geantwortet",
            "mention" => "hat dich erwähnt",
            "quote" => "hat deinen Beitrag zitiert",
            "subscribed-post" => "hat einen neuen Beitrag",
            "starterpack-joined" => "ist über dein Starterpaket dazugekommen",
            "verified" => "hat dein Konto verifiziert",
            "unverified" => "hat die Verifizierung deines Kontos zurückgenommen",
            _ => "",
        },
        "en" => reason switch
        {
            "like" => "liked your post",
            "repost" => "reposted your post",
            "like-via-repost" => "liked a post you reposted",
            "repost-via-repost" => "reposted a post you reposted",
            "follow" => "followed you",
            "reply" => "replied to your post",
            "mention" => "mentioned you",
            "quote" => "quoted your post",
            "subscribed-post" => "has a new post",
            "starterpack-joined" => "joined via your starter pack",
            "verified" => "verified your account",
            "unverified" => "removed the verification of your account",
            _ => "",
        },
        _ => reason switch
        {
            "like" => many ? "polubili Twój wpis" : "polubił(a) Twój wpis",
            "repost" => many ? "podali dalej Twój wpis" : "podał(a) dalej Twój wpis",
            "like-via-repost" => many ? "polubili wpis, który podałeś(-aś) dalej" : "polubił(a) wpis, który podałeś(-aś) dalej",
            "repost-via-repost" => many ? "podali dalej wpis, który podałeś(-aś) dalej" : "podał(a) dalej wpis, który podałeś(-aś) dalej",
            "follow" => many ? "obserwują Cię" : "obserwuje Cię",
            "reply" => "odpowiada na Twój wpis",
            "mention" => "wspomina o Tobie",
            "quote" => "cytuje Twój wpis",
            "subscribed-post" => "ma nowy wpis",
            "starterpack-joined" => "dołącza dzięki Twojemu pakietowi startowemu",
            "verified" => "weryfikuje Twoje konto",
            "unverified" => "cofa weryfikację Twojego konta",
            _ => "",
        },
    };

    public static string NotifyMe => L("Powiadomienia o nowych wpisach", "Mitteilungen über neue Beiträge", "Notifications about new posts");
    public static string NotifyOff => L("Wyłączone", "Aus", "Off");
    public static string NotifyPosts => L("Nowe wpisy", "Neue Beiträge", "New posts");
    public static string NotifyPostsAndReplies => L("Nowe wpisy i odpowiedzi", "Neue Beiträge und Antworten", "New posts and replies");
    public static string NotifyOn => L("Powiadomienia o nowych wpisach są włączone", "Mitteilungen über neue Beiträge sind an", "Notifications about new posts are on");

    public static string Follow => L("Obserwuj", "Folgen", "Follow");
    public static string FollowBack => L("Obserwuj również", "Zurückfolgen", "Follow back");
    public static string YouFollowThem => L("Obserwujesz", "Du folgst", "Following");
    public static string Unfollow => L("Przestań obserwować", "Nicht mehr folgen", "Unfollow");
    public static string FollowsYou => L("Obserwuje Cię", "Folgt dir", "Follows you");
    public static string CopyProfileLink => L("Kopiuj link do profilu", "Link zum Profil kopieren", "Copy link to profile");
    public static string CopyHandle => L("Kopiuj nazwę użytkownika", "Handle kopieren", "Copy handle");
    public static string SearchTheirPosts => L("Szukaj we wpisach", "In den Beiträgen suchen", "Search their posts");
    public static string BlockAccount => L("Zablokuj konto", "Konto blockieren", "Block account");
    public static string UnblockAccount => L("Odblokuj konto", "Blockierung aufheben", "Unblock account");
    public static string BlockQuestion(string name) => L($"Zablokować konto {name}? Nie będziecie widzieć swoich wpisów ani się nawzajem obserwować.",
        $"{name} blockieren? Ihr seht dann die Beiträge des anderen nicht mehr und könnt euch nicht mehr folgen.",
        $"Block {name}? You won't see each other's posts or be able to follow each other.");
    public static string Blocked => L("Zablokowano to konto.", "Das Konto ist blockiert.", "This account is blocked.");
    public static string Copied => L("Skopiowano.", "Kopiert.", "Copied.");

    public static string ShowWholeThread => L("Pokaż cały wątek", "Ganzen Thread anzeigen", "Show full thread");

    public static string Moderation => L("Moderacja", "Moderation", "Moderation");
    public static string AddToLists => L("Dodaj do list", "Zu Listen hinzufügen", "Add to lists");
    public static string ListsFor(string name) => L($"Listy: {name}", $"Listen: {name}", $"Lists: {name}");
    public static string NoOwnLists => L("Nie masz jeszcze żadnych list. Listy możesz tworzyć w aplikacji Bluesky.",
        "Du hast noch keine Listen. Listen kannst du in der Bluesky-App anlegen.", "You don't have any lists yet. You can create lists in the Bluesky app.");
    public static string ModerationListShort => L("moderacyjna", "Moderation", "moderation");
    public static string ReportAccount => L("Zgłoś konto", "Konto melden", "Report account");
    public static string ReportPost => L("Zgłoś wpis", "Beitrag melden", "Report post");
    public static string ReportWhy => L("Dlaczego to zgłaszasz? Zgłoszenie trafia do moderacji Bluesky.",
        "Warum meldest du das? Die Meldung geht an die Moderation von Bluesky.", "Why are you reporting this? The report goes to Bluesky's moderation team.");
    public static string ReportSpam => L("Spam", "Spam", "Spam");
    public static string ReportSpamHint => L("Nadmierne wzmianki, odpowiedzi lub powtarzające się treści", "Übermäßige Erwähnungen, Antworten oder sich wiederholende Inhalte", "Excessive mentions, replies or repetitive content");
    public static string ReportViolation => L("Naruszenie zasad", "Regelverstoß", "Rule violation");
    public static string ReportViolationHint => L("Treści niezgodne z prawem lub warunkami korzystania", "Inhalte, die gegen Gesetze oder Nutzungsbedingungen verstoßen", "Content that breaks the law or the terms of service");
    public static string ReportMisleading => L("Wprowadzanie w błąd", "Irreführend", "Misleading");
    public static string ReportMisleadingHint => L("Podszywanie się, dezinformacja lub fałszywe twierdzenia", "Identitätsbetrug, Desinformation oder falsche Behauptungen", "Impersonation, misinformation or false claims");
    public static string ReportSexual => L("Niechciane treści seksualne", "Unerwünschte sexuelle Inhalte", "Unwanted sexual content");
    public static string ReportSexualHint => L("Nagość lub pornografia bez odpowiedniego oznaczenia", "Nacktheit oder Pornografie ohne passende Kennzeichnung", "Nudity or pornography without a proper label");
    public static string ReportRude => L("Nękanie lub obraźliwe zachowanie", "Belästigung oder beleidigendes Verhalten", "Harassment or abusive behaviour");
    public static string ReportRudeHint => L("Groźby, nienawiść lub zastraszanie", "Drohungen, Hass oder Einschüchterung", "Threats, hate or intimidation");
    public static string ReportOther => L("Inny powód", "Anderer Grund", "Other reason");
    public static string ReportOtherHint => L("Coś, czego nie ma na liście", "Etwas, das hier nicht aufgeführt ist", "Something not listed here");
    public static string ReportDetails => L("Dodatkowe informacje (opcjonalnie)", "Weitere Angaben (optional)", "Additional details (optional)");
    public static string ReportSend => L("Wyślij zgłoszenie", "Meldung senden", "Send report");
    public static string ReportSent => L("Dziękujemy, zgłoszenie zostało wysłane.", "Danke, die Meldung wurde gesendet.", "Thank you, the report was sent.");
    public static string ModerationLists => L("Listy moderacyjne", "Moderationslisten", "Moderation lists");
    public static string ModerationListsHint => L("Subskrybowane listy, których członków wyciszasz lub blokujesz. Nowe listy można subskrybować w aplikacji Bluesky.",
        "Abonnierte Listen, deren Mitglieder du stummschaltest oder blockierst. Neue Listen kannst du in der Bluesky-App abonnieren.",
        "Subscribed lists whose members you mute or block. You can subscribe to new lists in the Bluesky app.");
    public static string NoModerationLists => L("Nie subskrybujesz żadnych list moderacyjnych.", "Du hast keine Moderationslisten abonniert.", "You aren't subscribed to any moderation lists.");
    public static string ListMuted => L("wyciszona", "stummgeschaltet", "muted");
    public static string ListBlocked => L("zablokowana", "blockiert", "blocked");
    public static string Unsubscribe => L("Zrezygnuj", "Abbestellen", "Unsubscribe");
    public static string ShowMedia => L("Pokaż", "Anzeigen", "Show");
    public static string AdultContentTitle => L("Treści dla dorosłych", "Inhalte für Erwachsene", "Adult content");
    public static string AllowAdultContent => L("Zezwalaj na treści dla dorosłych", "Inhalte für Erwachsene erlauben", "Allow adult content");
    public static string AdultContentHint => L("Bez tej zgody wpisy z nagością i treściami seksualnymi są zawsze ukryte. Ustawienia są zapisywane na Twoim koncie.",
        "Ohne diese Zustimmung sind Beiträge mit Nacktheit und sexuellen Inhalten immer ausgeblendet. Die Einstellungen werden in deinem Konto gespeichert.",
        "Without this consent, posts with nudity and sexual content are always hidden. The settings are saved in your account.");
    public static string Porn => L("Pornografia", "Pornografie", "Pornography");
    public static string PornHint => L("Treści seksualne o charakterze jednoznacznym", "Eindeutig sexuelle Inhalte", "Explicit sexual content");
    public static string ContentWarning => L("Ostrzeżenie o treści", "Inhaltswarnung", "Content warning");
    public static string AddContentWarning => L("Dodaj ostrzeżenie o treści", "Inhaltswarnung hinzufügen", "Add content warning");
    public static string ContentWarningHint => L("Zaznacz, co pasuje do dodanych zdjęć lub filmu. Inni zobaczą je wtedy dopiero po kliknięciu albo wcale, zależnie od swoich ustawień.",
        "Wähle, was auf deine Bilder oder das Video zutrifft. Andere sehen sie dann je nach ihren Einstellungen erst nach einem Klick oder gar nicht.",
        "Choose what applies to your images or video. Depending on their settings, others will see them only after a click or not at all.");
    public static string LabelSuggestive => L("Sugestywne", "Anzüglich", "Suggestive");
    public static string LabelNudity => L("Nagość", "Nacktheit", "Nudity");
    public static string LabelAdult => L("Dla dorosłych", "Nur für Erwachsene", "Adult");
    public static string LabelGraphic => L("Niepokojąca treść", "Verstörende Inhalte", "Graphic media");
    public static string Other => L("Inne", "Sonstiges", "Other");
    public static string ToTop => L("Do góry", "Nach oben", "Back to top");
    public static string Sexual => L("Treści o charakterze seksualnym", "Sexuell anzügliche Inhalte", "Sexually suggestive content");
    public static string SexualHint => L("Nagość lub sugestywne treści, które nie są pornografią", "Nacktheit oder anzügliche Inhalte, die keine Pornografie sind", "Nudity or suggestive content that isn't pornography");
    public static string Nudity => L("Nagość nieerotyczna", "Nicht-erotische Nacktheit", "Non-sexual nudity");
    public static string NudityHint => L("Na przykład sztuka albo edukacja", "Zum Beispiel Kunst oder Bildung", "For example art or education");
    public static string GraphicMedia => L("Drastyczne treści", "Drastische Inhalte", "Graphic content");
    public static string GraphicMediaHint => L("Przemoc, krew, wypadki", "Gewalt, Blut, Unfälle", "Violence, blood, accidents");
    public static string ModeShow => L("Pokaż", "Anzeigen", "Show");
    public static string ModeWarn => L("Ostrzegaj", "Warnen", "Warn");
    public static string ModeHide => L("Ukryj", "Ausblenden", "Hide");
    public static string MutedWordsTitle => L("Wyciszone słowa i tagi", "Stummgeschaltete Wörter und Tags", "Muted words and tags");
    public static string MutedWordsHint => L("Wpisy z tymi słowami lub tagami nie pojawiają się na stronie głównej, w kanałach ani w wyszukiwaniu. Lista jest zapisywana na Twoim koncie, więc działa też w innych aplikacjach.",
        "Beiträge mit diesen Wörtern oder Tags erscheinen nicht auf der Startseite, in Feeds oder in der Suche. Die Liste wird in deinem Konto gespeichert und gilt deshalb auch in anderen Apps.",
        "Posts with these words or tags don't appear on the home page, in feeds or in search. The list is saved in your account, so it also works in other apps.");
    public static string MutedWordPlaceholder => L("Słowo, wyrażenie lub #tag", "Wort, Ausdruck oder #Tag", "Word, phrase or #tag");
    public static string MuteInTextAndTags => L("Tekst i tagi", "Text und Tags", "Text and tags");
    public static string MuteInTagsOnly => L("Tylko tagi", "Nur Tags", "Tags only");
    public static string MuteFor => L("Na jak długo", "Wie lange", "For how long");
    public static string Forever => L("Na zawsze", "Für immer", "Forever");
    public static string For24Hours => L("24 godziny", "24 Stunden", "24 hours");
    public static string For7Days => L("7 dni", "7 Tage", "7 days");
    public static string For30Days => L("30 dni", "30 Tage", "30 days");
    public static string Add => L("Dodaj", "Hinzufügen", "Add");
    public static string Remove => L("Usuń", "Entfernen", "Remove");
    public static string NoMutedWords => L("Nie wyciszono jeszcze żadnych słów.", "Noch keine Wörter stummgeschaltet.", "No words muted yet.");
    public static string Until(DateTimeOffset at) => L("do ", "bis ", "until ") + at.ToLocalTime().ToString(L("d MMMM yyyy, HH:mm", "d. MMMM yyyy, HH:mm", "d MMMM yyyy, HH:mm"), Culture);
    public static string Expired => L("wygasło", "abgelaufen", "expired");
    public static string MutedAccounts => L("Wyciszone konta", "Stummgeschaltete Konten", "Muted accounts");
    public static string MutedAccountsHint => L("Wpisy tych kont nie są pokazywane. One o tym nie wiedzą.", "Beiträge dieser Konten werden nicht angezeigt. Die Konten erfahren davon nichts.", "Posts from these accounts aren't shown. The accounts don't know about it.");
    public static string BlockedAccounts => L("Zablokowane konta", "Blockierte Konten", "Blocked accounts");
    public static string BlockedAccountsHint => L("Zablokowane konta nie mogą odpowiadać na Twoje wpisy, wspominać Cię ani wchodzić z Tobą w interakcje.",
        "Blockierte Konten können nicht auf deine Beiträge antworten, dich erwähnen oder anderweitig mit dir interagieren.",
        "Blocked accounts can't reply to your posts, mention you or otherwise interact with you.");
    public static string NoMutedAccounts => L("Nie wyciszono żadnych kont.", "Keine Konten stummgeschaltet.", "No accounts muted.");
    public static string NoBlockedAccounts => L("Nie zablokowano żadnych kont.", "Keine Konten blockiert.", "No accounts blocked.");
    public static string SignInForModeration => L("Zaloguj się, aby zarządzać moderacją.", "Melde dich an, um die Moderation zu verwalten.", "Sign in to manage moderation.");
    public static string HideReposts => L("Ukryj podania dalej", "Geteilte Beiträge ausblenden", "Hide reposts");
    public static string ShowReposts => L("Pokaż podania dalej", "Geteilte Beiträge anzeigen", "Show reposts");
    public static string RepostsHidden(string name) => L($"Podania dalej konta {name} są ukryte.", $"Von {name} geteilte Beiträge sind ausgeblendet.", $"Reposts from {name} are hidden.");

    public static string Comments => L("Komentarze", "Kommentare", "Comments");
    public static string CommentsShowAs => L("Pokazuj komentarze", "Kommentare anzeigen", "Show comments");
    public static string CommentTree => L("Jako drzewo", "Als Baum", "As a tree");
    public static string CommentTreeHint => L("Odpowiedzi stoją pod komentarzem, na który odpowiadają, z wcięciem.",
        "Antworten stehen eingerückt unter dem Kommentar, auf den sie antworten.", "Replies appear indented under the comment they answer.");
    public static string CommentList => L("Jako listę", "Als Liste", "As a list");
    public static string CommentListHint => L("Wszystkie komentarze jeden pod drugim, od najstarszego. Przy odpowiedziach widać, do kogo są skierowane.",
        "Alle Kommentare untereinander, der älteste zuerst. Bei Antworten steht, an wen sie gerichtet sind.",
        "All comments one below the other, oldest first. Replies show who they're addressed to.");

    public static string Interactions => L("Ustawienia interakcji", "Interaktionen", "Interaction settings");
    public static string InteractionsHint => L("Te ustawienia obowiązują domyślnie dla nowych wpisów. W edytorze możesz je zmienić dla pojedynczego wpisu.",
        "Diese Einstellungen gelten als Vorgabe für neue Beiträge. Im Editor kannst du sie für einzelne Beiträge ändern.",
        "These settings are the default for new posts. You can change them for a single post in the editor.");
    public static string WhoCanComment => L("Kto może komentować", "Wer darf kommentieren", "Who can comment");
    public static string Anyone => L("Wszyscy", "Alle", "Everyone");
    public static string Nobody => L("Nikt", "Niemand", "Nobody");
    public static string YourFollowers => L("Twoi obserwujący", "Deine Follower", "Your followers");
    public static string PeopleYouFollow => L("Osoby, które obserwujesz", "Leute, denen du folgst", "People you follow");
    public static string PeopleYouMention => L("Osoby, o których wspominasz", "Leute, die du erwähnst", "People you mention");
    public static string FromYourLists => L("Osoby z Twoich list", "Leute aus deinen Listen", "People from your lists");
    public static string NoLists => L("Nie masz jeszcze żadnych list.", "Du hast noch keine Listen.", "You don't have any lists yet.");
    public static string AllowQuotes => L("Zezwalaj na cytowanie wpisu", "Zitieren des Beitrags erlauben", "Allow quoting the post");
    public static string AnyoneCanComment => L("Wszyscy mogą komentować", "Alle dürfen kommentieren", "Everyone can comment");
    public static string NobodyCanComment => L("Nikt nie może komentować", "Niemand darf kommentieren", "Nobody can comment");
    public static string SomeCanComment => L("Ograniczone komentarze", "Eingeschränkte Kommentare", "Limited comments");
    public static string NoQuotes => L("bez cytowania", "ohne Zitieren", "no quotes");
    public static string Allowed => L("Tak", "Ja", "Yes");
    public static string NotAllowed => L("Nie", "Nein", "No");
    public static string AccentEuBlue => L("Błękit europejski", "Europablau", "European blue");
    public static string AccentBlue => L("Niebieski", "Blau", "Blue");
    public static string AccentTeal => L("Morski", "Petrol", "Teal");
    public static string AccentGreen => L("Zielony", "Grün", "Green");
    public static string AccentGold => L("Złoty", "Gold", "Gold");
    public static string AccentOrange => L("Pomarańczowy", "Orange", "Orange");
    public static string AccentRed => L("Czerwony", "Rot", "Red");
    public static string AccentPink => L("Różowy", "Rosa", "Pink");
    public static string AccentViolet => L("Fioletowy", "Violett", "Violet");
    public static string PostLanguagesInfo => L("Najwyżej trzy języki. Bez wyboru język pozostaje nieokreślony.", "Höchstens drei Sprachen. Ohne Auswahl bleibt die Sprache offen.", "Up to three languages. Without a choice, no language is set.");
    public static string NoLanguage => L("Nie określono", "Ohne Angabe", "Not specified");
    public static string AddVideo => L("Dodaj wideo", "Video hinzufügen", "Add video");
    public static string RemoveVideo => L("Usuń wideo", "Video entfernen", "Remove video");
    public static string VideoTooLong => L("Wideo może trwać najwyżej 3 minuty.", "Ein Video darf höchstens 3 Minuten lang sein.", "A video can be at most 3 minutes long.");
    public static string VideoTooLarge => L("Wideo może mieć najwyżej 100 MB.", "Ein Video darf höchstens 100 MB groß sein.", "A video can be at most 100 MB.");
    public static string TrimVideo => L("Przytnij wideo", "Video zuschneiden", "Trim video");
    public static string TrimHint => L("Bluesky przyjmuje wideo do 3 minut i 100 MB. Wybierz fragment, a EUforia przygotuje go do wysłania. Oryginał pozostaje bez zmian.",
        "Bluesky nimmt Videos bis 3 Minuten und 100 MB an. Wähle einen Ausschnitt, EUforia bereitet ihn zum Hochladen vor. Das Original bleibt unverändert.",
        "Bluesky accepts videos up to 3 minutes and 100 MB. Pick a section and EUforia prepares it for upload. The original stays unchanged.");
    public static string TrimStart => L("Początek", "Anfang", "Start");
    public static string TrimEnd => L("Koniec", "Ende", "End");
    public static string TrimLength(string length) => L($"Długość: {length} (najwyżej 3:00)", $"Länge: {length} (höchstens 3:00)", $"Length: {length} (at most 3:00)");
    public static string TrimQuality => L("Jakość", "Qualität", "Quality");
    public static string TrimAction => L("Przytnij", "Zuschneiden", "Trim");
    public static string TrimFailed => L("Nie udało się przyciąć wideo.", "Das Video konnte nicht zugeschnitten werden.", "The video could not be trimmed.");
    public static string TrimStillTooLarge => L("Fragment jest nadal większy niż 100 MB. Wybierz krótszy fragment albo 720p.",
        "Der Ausschnitt ist noch größer als 100 MB. Wähle einen kürzeren Ausschnitt oder 720p.", "The section is still larger than 100 MB. Pick a shorter section or 720p.");
    public static string VideoUnreadable => L("Nie można odczytać tego wideo.", "Dieses Video lässt sich nicht lesen.", "This video can't be read.");
    public static string VideoLimit => L("Dzienny limit wideo został osiągnięty. Spróbuj ponownie później.", "Das tägliche Videolimit ist erreicht. Versuche es später noch einmal.", "The daily video limit has been reached. Try again later.");
    public static string VideoFailed => L("Nie udało się przetworzyć wideo.", "Das Video konnte nicht verarbeitet werden.", "The video could not be processed.");
    public static string VideoUploading(int percent) => L($"Przesyłam wideo… {percent}%", $"Video wird hochgeladen… {percent} %", $"Uploading video… {percent}%");
    public static string ImageUploading(int index, int count) => count == 1 ? L("Przesyłam obraz…", "Bild wird hochgeladen…", "Uploading image…")
        : L($"Przesyłam obraz {index} z {count}…", $"Bild {index} von {count} wird hochgeladen…", $"Uploading image {index} of {count}…");
    public static string Publishing(bool comment) => comment ? L("Publikuję komentarz…", "Kommentar wird veröffentlicht…", "Publishing comment…")
        : L("Publikuję wpis…", "Beitrag wird veröffentlicht…", "Publishing post…");
    public static string PublishingPart(int index, int count) => L($"Publikuję część {index} z {count}…", $"Teil {index} von {count} wird veröffentlicht…", $"Publishing part {index} of {count}…");
    public static string VideoProcessing(int percent) => L($"Przetwarzam wideo… {percent}%", $"Video wird verarbeitet… {percent} %", $"Processing video… {percent}%");
    public static string AddGif => L("Dodaj GIF", "GIF hinzufügen", "Add GIF");
    public static string RemoveGif => L("Usuń GIF", "GIF entfernen", "Remove GIF");
    public static string GifSearch => L("Szukaj GIF-ów", "GIFs suchen", "Search GIFs");
    public static string NoGifs => L("Nie znaleziono GIF-ów.", "Keine GIFs gefunden.", "No GIFs found.");
    public static string GifsByKlipy => L("GIF-y dostarcza KLIPY", "GIFs von KLIPY", "GIFs by KLIPY");
    public static string GifSoon => L("Dodaj GIF (wkrótce)", "GIF hinzufügen (bald)", "Add GIF (soon)");
    public static string Emoji => "Emoji";
    public static string EmojiSearch => L("Szukaj emoji, na przykład „serce”", "Emoji suchen, zum Beispiel „Herz“", "Search emoji, for example “heart”");
    public static string NoEmojis => L("Nie znaleziono emoji.", "Kein passendes Emoji gefunden.", "No emoji found.");
    public static string NoRecentEmojis => L("Tu pojawią się ostatnio używane emoji.", "Hier erscheinen die zuletzt verwendeten Emojis.", "Recently used emoji appear here.");
    public static string SkinToneHint => L("Kolor skóry: kliknij emoji prawym przyciskiem.", "Hautfarbe: mit der rechten Maustaste auf das Emoji klicken.", "Skin tone: right-click the emoji.");
    public static string[] EmojiGroups =>
    [
        L("Ostatnio używane", "Zuletzt verwendet", "Recently used"),
        L("Buźki i emocje", "Smileys und Gefühle", "Smileys and emotion"),
        L("Ludzie", "Personen", "People"),
        L("Zwierzęta i przyroda", "Tiere und Natur", "Animals and nature"),
        L("Jedzenie i napoje", "Essen und Trinken", "Food and drink"),
        L("Podróże i miejsca", "Reisen und Orte", "Travel and places"),
        L("Aktywności", "Aktivitäten", "Activities"),
        L("Przedmioty", "Objekte", "Objects"),
        L("Symbole", "Symbole", "Symbols"),
        L("Flagi", "Flaggen", "Flags"),
    ];
    public static string Publish => L("Opublikuj", "Veröffentlichen", "Post");
    public static string PublishHint => L("Opublikuj (Ctrl+Enter)", "Veröffentlichen (Strg+Enter)", "Post (Ctrl+Enter)");
    public static string PostLanguage => L("Język wpisu", "Sprache des Beitrags", "Post language");
    public static string PostLanguageHint => L("Język pomaga innym znaleźć Twój wpis i działa w filtrach języka.",
        "Die Sprache hilft anderen, deinen Beitrag zu finden, und wirkt in Sprachfiltern.", "The language helps others find your post and works with language filters.");
    public static string Published => L("Wpis został opublikowany.", "Der Beitrag wurde veröffentlicht.", "The post was published.");
    public static string ShowPost => L("Pokaż", "Anzeigen", "Show");

    // Medien
    public static string MediaAndContent => L("Multimedia i treści", "Medien und Inhalte", "Media and content");
    public static string ExternalMedia => L("Multimedia zewnętrzne", "Externe Medien", "External media");
    public static string ExternalMediaInfo => L("Multimedia zewnętrzne mogą umożliwiać innym serwisom zbieranie informacji o Tobie i Twoim urządzeniu. Odtwarzacz łączy się z serwisem dopiero po naciśnięciu przycisku odtwarzania.",
        "Externe Medien können anderen Diensten erlauben, Daten über dich und dein Gerät zu sammeln. Der Player verbindet sich erst mit dem Dienst, wenn du auf Abspielen drückst.",
        "External media may let other services collect information about you and your device. The player only connects to the service once you press play.");
    public static string EnablePlayersFor => L("Włącz odtwarzacz dla", "Player einschalten für", "Enable player for");
    public static string Play(string service) => L($"Odtwórz: {service}", $"Abspielen: {service}", $"Play: {service}");

    // Aktionen
    public static string Post => L("Wpis", "Beitrag", "Post");
    public static string OpenPost => L("otwórz wpis", "Beitrag öffnen", "open post");
    public static string PostNotFound => L("Ten wpis nie jest dostępny.", "Dieser Beitrag ist nicht verfügbar.", "This post isn't available.");
    public static string PinnedPost => L("Przypięty wpis", "Angehefteter Beitrag", "Pinned post");
    public static string Comment(long count) => L($"Komentarze: {count}", $"Kommentare: {count}", $"Comments: {count}");
    public static string Like(long count) => L($"Polub (polubienia: {count})", $"Gefällt mir (bisher {count})", $"Like ({count} likes)");
    public static string Unlike(long count) => L($"Cofnij polubienie (polubienia: {count})", $"Gefällt mir zurücknehmen (bisher {count})", $"Unlike ({count} likes)");
    public static string Repost(long count) => L($"Podaj dalej (podane dalej: {count})", $"Teilen (bisher {count}-mal geteilt)", $"Repost ({count} reposts)");
    public static string UndoRepost(long count) => L($"Cofnij podanie dalej (podane dalej: {count})", $"Teilen zurücknehmen (bisher {count}-mal geteilt)", $"Undo repost ({count} reposts)");
    public static string RepostAction => L("Podaj dalej", "Teilen", "Repost");
    public static string UndoRepostAction => L("Cofnij podanie dalej", "Teilen zurücknehmen", "Undo repost");
    public static string QuoteAction => L("Cytuj", "Zitieren", "Quote");
    public static string QuoteDisabled => L("Autor nie zezwala na cytowanie", "Zitieren nicht erlaubt", "Quoting not allowed");
    public static string WriteQuote => L("Dodaj komentarz do cytatu", "Schreib etwas zum Zitat", "Add a comment to the quote");
    public static string Count(long count) => count switch
    {
        0 => "",
        < 10_000 => count.ToString("N0", Culture),
        < 1_000_000 => (count / 1000).ToString("N0", Culture) + L(" tys.", " Tsd.", "K"),
        _ => (count / 1_000_000.0).ToString("0.#", Culture) + L(" mln", " Mio.", "M"),
    };
    public static string More => L("Więcej", "Mehr", "More");
    public static string Translate => L("Przetłumacz w DeepL (w przeglądarce)", "Mit DeepL übersetzen (im Browser)", "Translate with DeepL (in browser)");
    public static string CopyText => L("Kopiuj tekst", "Text kopieren", "Copy text");
    public static string CopyLink => L("Kopiuj link", "Link kopieren", "Copy link");
    public static string OpenInBrowserMenu => L("Otwórz w przeglądarce", "Im Browser öffnen", "Open in browser");
    public static string MoreLikeThis => L("Więcej takich wpisów", "Mehr davon anzeigen", "Show more like this");
    public static string LessLikeThis => L("Mniej takich wpisów", "Weniger davon anzeigen", "Show less like this");
    public static string FeedRated => L("Opinia trafiła do autora kanału.", "Deine Rückmeldung ging an den Feed.", "Your feedback was sent to the feed.");
    public static string FeedRatingNeedsSignIn => L("Ta funkcja jest nowa i wymaga jednorazowego ponownego zalogowania.", "Diese Funktion ist neu. Dafür musst du dich einmal neu anmelden.", "This feature is new. You need to sign in again once to use it.");
    public static string HidePost => L("Ukryj ten wpis", "Diesen Beitrag ausblenden", "Hide this post");
    public static string PostHidden => L("Wpis został ukryty.", "Der Beitrag ist ausgeblendet.", "The post is hidden.");
    public static string MuteAccount => L("Wycisz konto", "Konto stummschalten", "Mute account");
    public static string UnmuteAccount => L("Wyłącz wyciszenie konta", "Stummschaltung aufheben", "Unmute account");
    public static string AccountMuted(string name) => L($"Wyciszono konto: {name}.", $"{name} ist stummgeschaltet.", $"{name} is muted.");
    public static string Undo => L("Cofnij", "Rückgängig", "Undo");
    public static string PinToProfile => L("Przypnij do profilu", "Im Profil anheften", "Pin to profile");
    public static string UnpinFromProfile => L("Odepnij od profilu", "Vom Profil lösen", "Unpin from profile");
    public static string DeletePost => L("Usuń wpis", "Beitrag löschen", "Delete post");
    public static string DeleteQuestion => L("Czy na pewno usunąć ten wpis? Tego nie można cofnąć.", "Diesen Beitrag wirklich löschen? Das lässt sich nicht rückgängig machen.", "Really delete this post? This can't be undone.");
    public static string Delete => L("Usuń", "Löschen", "Delete");
    public static string WriteReply => L("Napisz komentarz", "Kommentar schreiben", "Write a comment");
    public static string CommentAction => L("Skomentuj", "Kommentieren", "Comment");
    public static string CommentPublished => L("Komentarz został opublikowany.", "Der Kommentar wurde veröffentlicht.", "The comment was published.");
    public static string SendReply => L("Odpowiedz", "Antworten", "Reply");
    public static string ReplyLanguage => L("Język komentarza", "Sprache des Kommentars", "Comment language");
    public static string RepliesDisabled => L("Autor ograniczył możliwość komentowania.", "Der Autor hat das Kommentieren eingeschränkt.", "The author has limited who can comment.");
    public static string NoReplies => L("Nie ma jeszcze komentarzy.", "Noch keine Kommentare.", "No comments yet.");

    // Profil
    public static string OpenProfile(string name) => L($"Otwórz profil: {name}", $"Profil öffnen: {name}", $"Open profile: {name}");
    public static string ProfileCounts(long followers, long follows, long posts) => Language switch
    {
        "de" => string.Create(Culture, $"Follower: {followers:N0} · Folgt: {follows:N0} · Beiträge: {posts:N0}"),
        "en" => string.Create(Culture, $"Followers: {followers:N0} · Following: {follows:N0} · Posts: {posts:N0}"),
        _ => string.Create(Culture, $"Obserwujący: {followers:N0} · Obserwowani: {follows:N0} · Wpisy: {posts:N0}"),
    };
    public static string FollowersCount(long n) => string.Create(Culture, $"{L("Obserwujący", "Follower", "Followers")}: {n:N0}");
    public static string FollowingCount(long n) => string.Create(Culture, $"{L("Obserwowani", "Folgt", "Following")}: {n:N0}");
    public static string PostsCount(long n) => string.Create(Culture, $"{L("Wpisy", "Beiträge", "Posts")}: {n:N0}");
    public static string Reactions => L("Reakcje", "Reaktionen", "Reactions");
    public static string SharedBy => L("Udostępnione", "Geteilt", "Reposts");
    public static string ShowAllPeople => L("Pokaż wszystkie osoby", "Alle Personen anzeigen", "Show everyone");
    public static string Followers => L("Obserwujący", "Follower", "Followers");
    public static string TheyFollow => L("Obserwowani", "Folgt", "Following");
    public static string On => L("Włączone", "Ein", "On");
    public static string Off => L("Wyłączone", "Aus", "Off");
    public static string NoPeople => L("Nie znaleziono żadnych kont.", "Keine Konten gefunden.", "No accounts found.");
    public static string PeopleIncomplete => L("Ta lista może być niepełna. Zaloguj się ponownie, a zobaczysz także konta widoczne tylko dla zalogowanych.",
        "Diese Liste ist vielleicht nicht vollständig. Melde dich neu an, dann siehst du auch Konten, die nur für Angemeldete sichtbar sind.",
        "This list may be incomplete. Sign in again to also see accounts that are only visible to signed-in users.");
    public static string TabPosts => L("Wpisy", "Beiträge", "Posts");
    public static string TabHashtags => L("Hasztagi", "Hashtags", "Hashtags");
    public static string TabReplies => L("Odpowiedzi", "Antworten", "Replies");
    public static string TabMedia => L("Multimedia", "Medien", "Media");
    public static string TabVideos => L("Wideo", "Videos", "Videos");
    public static string TabLikes => L("Polubione", "Gefällt mir", "Likes");
    public static string StarterPacks => L("Pakiety startowe", "Startpakete", "Starter packs");
    public static string StarterPack => L("Pakiet startowy", "Startpaket", "Starter pack");
    public static string NoStarterPacks => L("Nie znaleziono pakietów startowych.", "Keine Startpakete gefunden.", "No starter packs found.");
    public static string AccountsCount(long n) => string.Create(Culture, $"{L("Konta", "Konten", "Accounts")}: {n:N0}");
    public static string FollowAll => L("Obserwuj wszystkich", "Allen folgen", "Follow all");
    public static string FollowAllQuestion(int n) => L($"Nowe konta do obserwowania: {n}. Kontynuować?", $"Neue Konten, denen du dann folgst: {n}. Fortfahren?", $"New accounts you will follow: {n}. Continue?");
    public static string FollowAllDone => L("Obserwujesz już wszystkie te konta.", "Du folgst schon allen diesen Konten.", "You already follow all of these accounts.");
    public static string FollowedNow(int n) => L($"Nowo obserwowane konta: {n}.", $"Neu gefolgt: {n}.", $"Newly followed: {n}.");
    public static string TabPeople => L("Osoby", "Personen", "People");
    public static string AlertPosts => L("Powiadomienia systemu Windows", "Mitteilungen über Windows anzeigen", "Show notifications in Windows");
    public static string AlertPostsHint => L("Nowe odpowiedzi, wzmianki, polubienia, udostępnienia i obserwujący. Tylko dla aktywnego konta i gdy nie korzystasz właśnie z EUforii. Liczbę nieprzeczytanych pokazuje ikona.",
        "Neue Antworten, Erwähnungen, „Gefällt mir“, geteilte Beiträge und Follower. Nur für das aktive Konto und nur, wenn du nicht gerade in EUforia bist. Wie viele noch ungelesen sind, steht als Zahl am Symbol.",
        "New replies, mentions, likes, reposts and followers. Only for the active account, and only when you are not using EUforia at that moment. The number of unread ones is shown on the icon.");
    public static string AlertChats => L("Powiadomienia o wiadomościach na czacie", "Neue Chatnachrichten anzeigen", "Show new chat messages");
    public static string AlertChatsHint => L("Powiadomienie pokazuje nadawcę i treść wiadomości. Wyciszone czaty pozostają ciche.",
        "Der Hinweis zeigt Absender und Text der Nachricht. Stummgeschaltete Chats bleiben still.",
        "The notification shows the sender and the text of the message. Muted chats stay silent.");
    public static string StartAndClose => L("Uruchamianie i zamykanie", "Starten und Schließen", "Starting and closing");
    public static string Autostart => L("Uruchamiaj przy starcie systemu Windows", "Beim Start von Windows ausführen", "Run when Windows starts");
    public static string AutostartHint => L("EUforia uruchomi się po cichu w zasobniku obok zegara, jeśli działanie w zasobniku jest włączone poniżej. W przeciwnym razie otworzy się jej okno.",
        "EUforia startet leise im Infobereich neben der Uhr, wenn das Weiterlaufen dort unten eingeschaltet ist. Sonst öffnet sich das Fenster.",
        "EUforia starts quietly in the notification area next to the clock if running there is switched on below. Otherwise its window opens.");
    public static string AutostartBlocked => L("Uruchamianie jest wyłączone w systemie Windows. Możesz je włączyć tylko w ustawieniach systemu, w sekcji Aplikacje, Autostart.",
        "Der Start ist in Windows ausgeschaltet. Einschalten kannst du ihn nur in den Windows-Einstellungen unter Apps, Autostart.",
        "Starting is switched off in Windows. You can only switch it on in Windows Settings under Apps, Startup.");
    public static string OpenStartupApps => L("Otwórz ustawienia systemu Windows", "Windows-Einstellungen öffnen", "Open Windows Settings");
    public static string CloseToTray => L("Po zamknięciu działaj dalej w zasobniku", "Beim Schließen im Infobereich weiterlaufen", "Keep running in the notification area when closed");
    public static string CloseToTrayHint => L("Dzięki temu powiadomienia docierają także przy zamkniętym oknie. Aby zakończyć EUforię, kliknij jej ikonę obok zegara prawym przyciskiem myszy.",
        "So kommen Benachrichtigungen auch bei geschlossenem Fenster an. Ganz beenden kannst du EUforia mit einem Rechtsklick auf das Symbol neben der Uhr.",
        "This way notifications arrive even when the window is closed. To quit EUforia, right-click its icon next to the clock.");
    public static string StillRunning => L("EUforia nadal działa", "EUforia läuft weiter", "EUforia is still running");
    public static string StillRunningText => L("Znajdziesz ją w zasobniku obok zegara. Możesz to zmienić w Ustawieniach w sekcji „Uruchamianie i zamykanie”.",
        "Du findest es im Infobereich neben der Uhr. Ändern kannst du das in den Einstellungen unter „Starten und Schließen“.",
        "You can find it in the notification area next to the clock. You can change this in Settings under “Starting and closing”.");
    public static string OpenApp => L("Otwórz EUforię", "EUforia öffnen", "Open EUforia");
    public static string QuitApp => L("Zakończ", "Beenden", "Quit");
    public static string AutoplayVideos => L("Odtwarzaj filmy automatycznie", "Videos automatisch abspielen", "Play videos automatically");
    public static string AutoplayHint => L("Film dodany bezpośrednio do wpisu zaczyna się bez dźwięku, gdy jest mniej więcej na środku okna. Nie dotyczy połączeń z limitem danych.",
        "Direkt hochgeladene Videos starten ohne Ton, sobald sie ungefähr in der Mitte des Fensters stehen. Bei Verbindungen mit begrenztem Datenvolumen passiert das nicht.",
        "Videos uploaded directly to a post start without sound once they are roughly in the middle of the window. This does not happen on metered connections.");
    public static string VideoBarTransparency(int percent) => L($"Przezroczystość paska odtwarzania: {percent}%", $"Transparenz der Steuerleiste: {percent} %", $"Player bar transparency: {percent}%");
    public static string VideoBarHint => L("Dotyczy filmów dodanych bezpośrednio do wpisu. Im wyższa wartość, tym więcej widać z filmu, ale przyciski mogą być wtedy mniej wyraźne.",
        "Gilt für direkt hochgeladene Videos. Je höher der Wert, desto mehr siehst du vom Video. Die Knöpfe sind dann aber je nach Bild schwächer zu erkennen.",
        "Applies to videos uploaded directly to a post. The higher the value, the more of the video you see, but the buttons may be harder to make out.");
    public static string UpdateAvailable => L("W Microsoft Store jest nowa wersja EUforii.", "Im Microsoft Store gibt es eine neue Version von EUforia.", "A new version of EUforia is available in the Microsoft Store.");
    public static string OpenStore => L("Otwórz Store", "Store öffnen", "Open Store");
    public static string CheckForUpdates => L("Sprawdź aktualizacje", "Nach Updates suchen", "Check for updates");
    public static string UpToDate => L("Masz najnowszą wersję.", "Du hast die neueste Version.", "You have the latest version.");
    public static string UpdateCheckFailed => L("Nie udało się sprawdzić aktualizacji.", "Die Suche nach Updates hat nicht geklappt.", "Could not check for updates.");
    public static string ProfileNeedsSignIn => L("Aby zobaczyć swój profil, zaloguj się.", "Melde dich an, um dein Profil zu sehen.", "Sign in to see your profile.");

    // Suche
    public static string SearchPosts => L("Szukaj wpisów", "Beiträge suchen", "Search posts");
    public static string SearchHint => L("Szukaj słów, #hasztagów lub @osób. Obowiązuje Twój filtr języka.",
        "Suche nach Wörtern, #Hashtags oder @Personen. Dein Sprachfilter gilt dabei.", "Search for words, #hashtags or @people. Your language filter applies.");
    public static string SearchNeedsSignIn => L("Aby szukać, zaloguj się w ustawieniach.", "Melde dich in den Einstellungen an, um zu suchen.", "Sign in in the settings to search.");

    // Einstellungen
    public static string Account => L("Konto", "Konto", "Account");
    public static string Handle => L("Nazwa użytkownika", "Handle", "Handle");
    public static string HandleExample => L("nazwa.eurosky.social lub nazwa.bsky.social", "name.eurosky.social oder name.bsky.social", "name.eurosky.social or name.bsky.social");
    public static string SignInInfo => L("Logujesz się w przeglądarce bezpośrednio u swojego dostawcy. EUforia nie widzi Twojego hasła. Może czytać wpisy oraz, gdy tego chcesz, polubić je, podawać dalej, komentować, wyciszać konta oraz usuwać Twoje wpisy i przypinać je do profilu.",
        "Du meldest dich im Browser direkt bei deinem Anbieter an. EUforia sieht dein Passwort nicht. Die App kann Beiträge lesen und, wenn du es willst, liken, teilen, kommentieren, Konten stummschalten sowie deine Beiträge löschen und im Profil anheften.",
        "You sign in in the browser, directly with your provider. EUforia never sees your password. It can read posts and, when you want it to, like, repost and comment on them, mute accounts, and delete your posts or pin them to your profile.");
    public static string LanguagesTitle => L("Języki", "Sprachen", "Languages");
    public static string About => L("O aplikacji", "Über die App", "About");
    public static string AboutText => L("Lekki klient Eurosky i Bluesky", "Ein schlanker Client für Eurosky und Bluesky", "A lightweight client for Eurosky and Bluesky");
    public static string EmojiCredits => L("Lista emoji:", "Emoji-Liste:", "Emoji list:");
    public static string FlagCredits => L("Flagi i emoji (czcionka dostosowana):", "Flaggen und Emojis (Schrift angepasst):", "Flags and emoji (font modified):");
    public static string OpenSource => L("Otwarte oprogramowanie:", "Open Source:", "Open source:");
    public static string Version(string number) => L($"Wersja {number}", $"Version {number}", $"Version {number}");
    public static string Privacy => L("Ochrona danych", "Datenschutz", "Privacy");
    public static string Terms => L("Warunki użytkowania", "Nutzungsbedingungen", "Terms of use");
    public static string Back => L("Wstecz", "Zurück", "Back");
    public static string BackHint => L("Wstecz (Alt+←)", "Zurück (Alt+←)", "Back (Alt+←)");
    public static string SignIn => L("Zaloguj się", "Anmelden", "Sign in");
    public static string SignOut => L("Wyloguj się", "Abmelden", "Sign out");
    public static string Cancel => L("Anuluj", "Abbrechen", "Cancel");
    public static string Save => L("Zapisz", "Speichern", "Save");
    public static string EditProfile => L("Edytuj profil", "Profil bearbeiten", "Edit profile");
    public static string ProfileName => L("Nazwa wyświetlana", "Anzeigename", "Display name");
    public static string ProfileDescription => L("Opis", "Beschreibung", "Description");
    public static string ProfilePronouns => L("Zaimki", "Pronomen", "Pronouns");
    public static string ProfilePicture => L("Zdjęcie profilowe", "Profilbild", "Profile picture");
    public static string ProfileBanner => L("Baner", "Banner", "Banner");
    public static string ProfileLinksHeader => L("Linki", "Links", "Links");
    public static string AddLink => L("Dodaj link", "Link hinzufügen", "Add link");
    public static string LinkTitle => L("Tytuł (opcjonalnie)", "Titel (optional)", "Title (optional)");
    public static string LinkAddress => L("Adres, np. example.org", "Adresse, etwa example.org", "Address, e.g. example.org");
    public static string MoveUp => L("Przesuń w górę", "Nach oben", "Move up");
    public static string LinkInvalid(string url) => L($"To nie jest poprawny adres https: {url}", $"Das ist keine gültige https-Adresse: {url}", $"This is not a valid https address: {url}");
    public static string ChangePicture => L("Zmień", "Ändern", "Change");
    public static string TooLong(int used, int max) => L($"{used} z {max} – za długie", $"{used} von {max}, zu lang", $"{used} of {max}, too long");
    public static string NotSignedIn => L("Niezalogowano", "Nicht angemeldet", "Not signed in");
    public static string SignedInVia(string host) => L($"Zalogowano przez {host}", $"Angemeldet über {host}", $"Signed in via {host}");
    public static string LookingUpAccount => L("Szukanie konta…", "Konto wird gesucht…", "Looking up account…");
    public static string ContinueInBrowser => L("Zaloguj się w przeglądarce…", "Im Browser anmelden…", "Sign in in the browser…");
    public static string PostLanguagesTitle => L("Języki wpisów", "Sprachen der Beiträge", "Post languages");
    /// <summary>Anführungszeichen nach der Sprache: „…” im Polnischen, „…“ im Deutschen, “…” im Englischen.</summary>
    public static string Quoted(string text) => L($"„{text}”", $"„{text}“", $"“{text}”");
    public static string ScopeNotGranted => L("Twój dostawca nie przyznał jeszcze wszystkich uprawnień, bo pamięta starszy opis aplikacji. Spróbuj zalogować się ponownie za kilka minut.",
        "Dein Anbieter hat noch nicht alle Rechte erteilt, weil er eine ältere Beschreibung der App gespeichert hat. Bitte melde dich in ein paar Minuten noch einmal an.",
        "Your provider hasn't granted all permissions yet because it still has an older description of the app. Please sign in again in a few minutes.");
    public static string ScopeMissing => L("Ta funkcja wymaga uprawnienia, którego brakuje w Twoim logowaniu. Wyloguj się i zaloguj ponownie.",
        "Für diese Funktion fehlt deiner Anmeldung ein Recht. Bitte melde dich ab und neu an.",
        "Your sign-in is missing a permission for this feature. Please sign out and sign in again.");
    public static string Topics => L("W ATmosferze", "In der ATmosphäre", "In the ATmosphere");
    public static string Topic => L("Temat", "Thema", "Topic");
    public static string RightColumn => L("Prawa kolumna", "Rechte Spalte", "Right column");
    public static string AdjustColumn => L("Dostosuj kolumnę", "Spalte anpassen", "Customise column");
    public static string Weather => L("Pogoda", "Wetter", "Weather");
    public static string ShowWeatherHint => L("Pogoda teraz i na najbliższe trzy dni. Dane pochodzą z serwisu Open-Meteo, który otrzymuje tylko wybraną miejscowość, bez informacji o Twoim koncie.",
        "Das Wetter jetzt und an den nächsten drei Tagen. Die Daten kommen von Open-Meteo. Der Dienst erfährt nur den gewählten Ort, nichts über dein Konto.",
        "The weather now and for the next three days. The data comes from Open-Meteo, which only receives the place you pick and nothing about your account.");
    public static string OpenForecast => L("Otwórz prognozę", "Vorhersage öffnen", "Open forecast");
    public static string Next24Hours => L("Najbliższe 24 godziny", "Die nächsten 24 Stunden", "Next 24 hours");
    public static string Today => L("Dzisiaj", "Heute", "Today");
    public static string NextDays => L("Najbliższe dni", "Die nächsten Tage", "Next days");
    public static string RainChance => L("opady", "Niederschlag", "rain");
    public static string Wind => L("wiatr", "Wind", "wind");
    public static string WeatherPlace => L("Miejscowość", "Ort", "Place");
    public static string WeatherPlaceHint => L("Wpisz nazwę miejscowości", "Namen des Ortes eingeben", "Type the name of a place");
    public static string NoPlaceFound => L("Nie znaleziono takiej miejscowości.", "Kein passender Ort gefunden.", "No matching place found.");
    public static string WeatherSource => L("Dane: Open-Meteo.com", "Daten: Open-Meteo.com", "Data: Open-Meteo.com");
    public static string WeatherState(int code) => code switch
    {
        0 => L("bezchmurnie", "klar", "clear"),
        1 => L("przeważnie bezchmurnie", "überwiegend klar", "mostly clear"),
        2 => L("częściowe zachmurzenie", "teils bewölkt", "partly cloudy"),
        45 or 48 => L("mgła", "Nebel", "fog"),
        >= 51 and <= 57 => L("mżawka", "Nieselregen", "drizzle"),
        >= 61 and <= 67 => L("deszcz", "Regen", "rain"),
        >= 71 and <= 77 => L("śnieg", "Schnee", "snow"),
        >= 80 and <= 82 => L("przelotny deszcz", "Regenschauer", "rain showers"),
        85 or 86 => L("przelotny śnieg", "Schneeschauer", "snow showers"),
        >= 95 => L("burza", "Gewitter", "thunderstorm"),
        _ => L("pochmurno", "bedeckt", "overcast"),
    };
    public static string ShowNewsHint => L("Kilka nagłówków w językach Twojej osi czasu. Źródła wybierasz na stronie „Aktualności”.",
        "Ein paar Schlagzeilen in den Sprachen deiner Timeline. Die Quellen wählst du auf der Seite „Aktuelles“.",
        "A few headlines in the languages of your timeline. You pick the sources on the “News” page.");
    public static string ShowTopicsHint => L("W prawej kolumnie widać, o czym najwięcej pisze się teraz w ATmosferze, czyli w całej sieci Bluesky, Eurosky i innych. Tematy zestawia Bluesky, tylko po angielsku.",
        "In der rechten Spalte steht, worüber in der ATmosphäre, also im ganzen Netz von Bluesky, Eurosky und anderen, gerade am meisten geschrieben wird. Zusammengestellt werden die Themen von Bluesky, nur auf Englisch.",
        "The right column shows what people are writing about most right now in the ATmosphere, the whole network of Bluesky, Eurosky and others. Bluesky puts these topics together, in English only.");
    public static string PopularTags => L("Popularne hashtagi", "Beliebte Hashtags", "Popular hashtags");
    public static string ActiveAccounts => L("Najaktywniejsze konta", "Aktivste Konten", "Most active accounts");
    public static string NewsOutlets => L("Źródła", "Quellen", "Sources");
    public static string NoNewsOutlets => L("Nie wybrano żadnego źródła. Wybierz je przyciskiem u góry po prawej.", "Es ist keine Quelle gewählt. Oben rechts kannst du welche auswählen.", "No source is selected. You can choose some at the top right.");
    public static string Satire(string name) => L($"{name} (satyra)", $"{name} (Satire)", $"{name} (satire)");
    public static string AllNews => L("Wszystkie", "Alle", "All");
    public static string NoNewsForLanguages => L("Dla wybranych języków nie ma jeszcze żadnych mediów. Aktualności są po polsku, niemiecku i angielsku.",
        "Für die gewählten Sprachen gibt es noch keine Medien. Aktuelles gibt es auf Polnisch, Deutsch und Englisch.", "There are no news outlets for the selected languages yet. News is available in Polish, German and English.");
    public static string SignInForNews => L("Zaloguj się, aby zobaczyć aktualności.", "Melde dich an, um Aktuelles zu sehen.", "Sign in to see the news.");
    public static string News => L("Aktualności", "Aktuelles", "News");
    public static string Expand => L("rozwiń", "aufklappen", "expand");
    public static string Collapse => L("zwiń", "zuklappen", "collapse");
    public static string TrendsNote => L("Z Twojej osi czasu, ostatnie 24 godziny", "Aus deiner Timeline, letzte 24 Stunden", "From your timeline, last 24 hours");
    public static string PostsCount(int count) => L(count == 1 ? "1 wpis" : count % 10 is >= 2 and <= 4 && count % 100 is < 12 or > 14 ? $"{count} wpisy" : $"{count} wpisów", count == 1 ? "1 Beitrag" : $"{count} Beiträge", count == 1 ? "1 post" : $"{count} posts");
    public static string Feedback => L("Opinie i błędy", "Feedback und Fehler", "Feedback and bugs");
    public static string FeedbackInfo => L("Znalazłeś błąd albo masz pomysł? Napisz do autora EUforii.", "Einen Fehler gefunden oder eine Idee? Schreib dem Autor von EUforia.", "Found a bug or have an idea? Write to the author of EUforia.");
    public static string FeedbackByChat => L("Napisz na czacie", "Per Chat schreiben", "Send as chat");
    public static string FeedbackByMail => L("Napisz e-mail", "Per E-Mail schreiben", "Send by email");
    public static string FeedbackSubject => L("EUforia: opinia", "EUforia: Feedback", "EUforia: feedback");
    public static string SignInForSaved => L("Zaloguj się, aby zapisywać wpisy.", "Melde dich an, um Beiträge zu speichern.", "Sign in to save posts.");
    public static string EditPost => L("Edytuj wpis", "Beitrag bearbeiten", "Edit post");
    public static string EditTimeLeft(TimeSpan left) => L($"Edytuj ({left:m\\:ss})", $"Bearbeiten ({left:m\\:ss})", $"Edit ({left:m\\:ss})");
    public static string EditNote => L("Wpis można edytować raz, w ciągu 5 minut od publikacji. Zmienia się tylko tekst.", "Ein Beitrag lässt sich einmal bearbeiten, innerhalb von 5 Minuten nach dem Veröffentlichen. Geändert wird nur der Text.", "A post can be edited once, within 5 minutes of posting. Only the text changes.");
    public static string Edited => L("edytowano", "bearbeitet", "edited");
    public static string PostEdited => L("Wpis został zmieniony.", "Beitrag geändert.", "Post changed.");
    public static string PostChangedMeanwhile => L("Wpis został w międzyczasie zmieniony gdzie indziej.", "Der Beitrag wurde inzwischen anderswo geändert.", "The post was changed elsewhere in the meantime.");
    public static string EditNotConfirmed => L("Bluesky nie przyjął zmiany. Być może minęło już 5 minut, wpis był już edytowany albo konto jest młodsze niż 7 dni.", "Bluesky hat die Änderung nicht übernommen. Vielleicht sind die 5 Minuten vorbei, der Beitrag wurde schon einmal bearbeitet oder das Konto ist jünger als 7 Tage.", "Bluesky did not take the change. Maybe the 5 minutes are over, the post was already edited, or the account is less than 7 days old.");
    public static string PartsCount(int parts) => L($"{parts} części", $"{parts} Teile", $"{parts} parts");
    public static string DeleteLongQuestion(int parts) => L($"Czy na pewno usunąć ten wpis? Składa się z {parts} części i wszystkie zostaną usunięte. Tego nie można cofnąć.", $"Diesen Beitrag wirklich löschen? Er besteht aus {parts} Teilen, die alle gelöscht werden. Das lässt sich nicht rückgängig machen.", $"Really delete this post? It has {parts} parts and all of them will be deleted. This can't be undone.");
    public static string ShowMoreText => L("Pokaż więcej", "Mehr anzeigen", "Show more");
    public static string EditPart(int part, TimeSpan left) => L($"Edytuj część {part} ({left:m\\:ss})", $"Teil {part} bearbeiten ({left:m\\:ss})", $"Edit part {part} ({left:m\\:ss})");
    public static string TooManyParts => L($"Najwyżej {LongPosts.MaxParts} części", $"Höchstens {LongPosts.MaxParts} Teile", $"At most {LongPosts.MaxParts} parts");
    public static string Part(int position, int count) => $"{position}/{count}";
    public static string Saved => L("Zapisane", "Gespeichert", "Saved");
    public static string SavePost => L("Zapisz wpis", "Beitrag speichern", "Save post");
    public static string UnsavePost => L("Usuń z zapisanych", "Aus „Gespeichert“ entfernen", "Remove from saved");
    public static string PostSaved => L("Zapisano. Znajdziesz go w „Zapisane“.", "Gespeichert. Du findest ihn unter „Gespeichert“.", "Saved. You can find it under “Saved”.");
    public static string NoSavedPosts => L("Nie masz jeszcze zapisanych wpisów. Zapisz wpis w jego menu „…“, a pojawi się tutaj. Widzisz je tylko Ty.", "Noch keine gespeicherten Beiträge. Speichere einen Beitrag über sein Menü „…“, dann erscheint er hier. Nur du siehst sie.", "No saved posts yet. Save a post from its “…” menu and it shows up here. Only you can see them.");
    public static string MiniNote => L("Mini z mu · otwiera się w mu", "Mini aus mu · öffnet sich in mu", "Mini from mu · opens in mu");
    public static string Chats => L("Czaty", "Chats", "Chats");
    public static string ChatRequests => L("Prośby", "Anfragen", "Requests");
    public static string NoChats => L("Nie masz jeszcze czatów. Napisz do kogoś z jego profilu.", "Noch keine Chats. Schreib jemandem über sein Profil.", "No chats yet. Message someone from their profile.");
    public static string NoChatRequests => L("Brak próśb o czat.", "Keine Anfragen.", "No requests.");
    public static string SignInForChats => L("Zaloguj się, aby czatować.", "Melde dich an, um zu chatten.", "Sign in to chat.");
    public static string UnreadChats(int count) => L($"Czaty: {count} nowych", $"Chats: {count} neu", $"Chats: {count} new");
    public static string WriteMessage => L("Napisz wiadomość", "Nachricht schreiben", "Write a message");
    public static string SendMessage => L("Wyślij", "Senden", "Send");
    public static string Message => L("Wiadomość", "Nachricht", "Message");
    public static string AcceptChat => L("Akceptuj", "Annehmen", "Accept");
    public static string ChatRequestNote(string name) => L($"{name} chce do Ciebie napisać. Gdy zaakceptujesz lub odpowiesz, czat trafi do Twoich czatów.",
        $"{name} möchte dir schreiben. Wenn du annimmst oder antwortest, wandert der Chat zu deinen Chats.",
        $"{name} wants to message you. Accept or reply to move the chat to your chats.");
    public static string LeaveChat => L("Opuść czat", "Chat verlassen", "Leave chat");
    public static string LeaveChatQuestion => L("Czat zniknie z Twojej listy. Pozostali nadal go widzą.", "Der Chat verschwindet aus deiner Liste. Die anderen sehen ihn weiter.", "The chat disappears from your list. The others still see it.");
    public static string MuteChat => L("Wycisz czat", "Chat stummschalten", "Mute chat");
    public static string UnmuteChat => L("Wyłącz wyciszenie czatu", "Stummschaltung aufheben", "Unmute chat");
    public static string DeleteForMe => L("Usuń u mnie", "Für mich löschen", "Delete for me");
    public static string MessageDeleted => L("Wiadomość usunięta", "Nachricht gelöscht", "Message deleted");
    public static string You => L("Ty", "Du", "You");
    public static string CannotMessage => L("Ta osoba nie przyjmuje od Ciebie wiadomości.", "Diese Person nimmt keine Nachrichten von dir an.", "This person doesn't accept messages from you.");
    public static string Accounts => L("Konta", "Konten", "Accounts");
    public static string AddAccount => L("Dodaj konto", "Konto hinzufügen", "Add account");
    public static string SignOutOf(string handle) => L($"Wyloguj @{handle}", $"@{handle} abmelden", $"Sign out @{handle}");
    public static string MoreLanguages => L("Więcej języków", "Weitere Sprachen", "More languages");
    public static string PostsWithoutLanguage => L("Wpisy bez podanego języka", "Beiträge ohne Sprachangabe", "Posts without a language");
    public static string Show => L("Pokazuj", "Anzeigen", "Show");
    public static string Hide => L("Ukrywaj", "Ausblenden", "Hide");

    // Seite im Browser nach der Anmeldung
    public static string BrowserDone => L("Gotowe. Możesz zamknąć tę kartę i wrócić do EUforii.", "Fertig. Du kannst diesen Tab schließen und zu EUforia zurückkehren.", "Done. You can close this tab and return to EUforia.");

    // Fehler
    public static string NoConnection => L("Brak połączenia z serwerem. Sprawdź połączenie z internetem.", "Keine Verbindung zum Server. Bitte prüfe deine Internetverbindung.", "No connection to the server. Please check your internet connection.");
    public static string Timeout => L("Serwer nie odpowiedział na czas.", "Der Server hat nicht rechtzeitig geantwortet.", "The server didn't respond in time.");
    public static string Unexpected(string message) => L($"Nieoczekiwany błąd: {message}", $"Unerwarteter Fehler: {message}", $"Unexpected error: {message}");
    public static string SessionExpired => L("Twoja sesja wygasła. Zaloguj się ponownie w ustawieniach.", "Deine Sitzung ist abgelaufen. Bitte melde dich in den Einstellungen neu an.", "Your session has expired. Please sign in again in the settings.");
    public static string HandleIncomplete => L("Podaj pełną nazwę użytkownika, na przykład nazwa.eurosky.social.", "Bitte gib das vollständige Handle ein, zum Beispiel name.eurosky.social.", "Please enter the full handle, for example name.eurosky.social.");
    public static string HandleNotFound(string handle) => L($"Nie znaleziono nazwy {handle}.", $"Das Handle {handle} wurde nicht gefunden.", $"The handle {handle} wasn't found.");
    public static string HandleNotLinked(string handle) => L($"Nazwa {handle} nie jest prawidłowo powiązana z kontem.", $"Das Handle {handle} ist nicht richtig mit einem Konto verknüpft.", $"The handle {handle} isn't properly linked to an account.");
    public static string NoServer(string handle) => L($"Dla {handle} nie podano serwera.", $"Für {handle} ist kein Server angegeben.", $"No server is given for {handle}.");
    public static string ServerError(string code) => L($"Serwer zgłosił błąd ({code}).", $"Der Server meldet einen Fehler ({code}).", $"The server reported an error ({code}).");
    public static string FeedUnavailable(string code) => L($"Ten kanał jest chwilowo niedostępny ({code}). Spróbuj ponownie za chwilę.",
        $"Dieser Feed ist gerade nicht erreichbar ({code}). Versuch es gleich noch einmal.", $"This feed is currently unavailable ({code}). Try again in a moment.");
    public static string SignInServerError(string code) => L($"Serwer logowania zgłosił błąd ({code}).", $"Der Anmeldeserver meldet einen Fehler ({code}).", $"The sign-in server reported an error ({code}).");
    public static string SignInMismatch => L("Odpowiedź serwera nie pasuje do tego logowania. Spróbuj jeszcze raz.", "Die Antwort des Servers passt nicht zu dieser Anmeldung. Bitte versuche es noch einmal.", "The server's answer doesn't match this sign-in. Please try again.");
    public static string SignInCancelled => L("Logowanie zostało anulowane.", "Die Anmeldung wurde abgebrochen.", "Sign-in was cancelled.");
    public static string SignInRefused(string code) => L($"Serwer odrzucił logowanie ({code}).", $"Der Server hat die Anmeldung abgelehnt ({code}).", $"The server refused the sign-in ({code}).");
    public static string SignInNoCode => L("Serwer nie przesłał kodu logowania.", "Der Server hat keinen Anmeldecode geschickt.", "The server didn't send a sign-in code.");
    public static string SignInServerInconsistent => L("Serwer logowania podaje sprzeczne dane.", "Der Anmeldeserver macht widersprüchliche Angaben.", "The sign-in server gives contradictory information.");
    public static string SignInServerAddress => L("Serwer logowania podaje nieprawidłowy adres.", "Der Anmeldeserver nennt eine ungültige Adresse.", "The sign-in server gives an invalid address.");
    public static string OtherAccount => L("Zalogowano się na inne konto niż podane.", "Du wurdest bei einem anderen Konto als dem angegebenen angemeldet.", "You were signed in to a different account than the one entered.");
}
