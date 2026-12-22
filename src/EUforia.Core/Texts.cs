using System.Globalization;

namespace EUforia.Core;

/// <summary>
/// Alle sichtbaren Texte der App, zurzeit nur auf Polnisch. Deutsch und Englisch kommen später dazu,
/// deshalb stehen Texte nur hier und nie direkt in Oberfläche oder Logik.
/// </summary>
public static class Texts
{
    public static CultureInfo Culture { get; } = CultureInfo.GetCultureInfo("pl-PL");

    // Menü und Seiten
    public static string Menu => "Menu";
    public static string Home => "Strona główna";
    public static string Explore => "Odkrywaj";
    public static string Search => "Szukaj";
    public static string Profile => "Profil";
    public static string Settings => "Ustawienia";
    public static string Refresh => "Odśwież";
    public static string RefreshHint => "Odśwież (F5)";

    // Startseite
    public static string WelcomeTitle => "Witaj w EUforii";
    public static string WelcomeText => "Zaloguj się kontem Eurosky lub Bluesky, aby czytać swoją oś czasu.";
    public static string WelcomeAgain => "EUforia ma nowe funkcje i potrzebuje na nie Twojej zgody. Zaloguj się jeszcze raz.";
    public static string GoToSignIn => "Przejdź do logowania";

    public static string QuoteOfTheDay => "Myśl dnia";

    // Feeds
    public static string Following => "Obserwowani";
    public static string Feeds => "Kanały";
    public static string PinnedFeeds => "Przypięte kanały";
    public static string FindFeeds => "Odkryj nowe kanały";
    public static string FindFeedsHint => "Szukaj kanałów";
    public static string FeedsInfo => "Kanał to lista wpisów, którą według własnych reguł układa jego autor. Przypięte kanały są na stronie głównej. Twój wybór dotyczy tylko EUforii.";
    public static string FollowingInfo => "Wpisy osób, które obserwujesz. Zawsze na pierwszym miejscu.";
    public static string FeedBy(string handle) => $"Autor: @{handle}";
    public static string Pin => "Przypnij";
    public static string Unpin => "Odepnij";
    public static string PinFeed(string name) => $"Przypnij kanał: {name}";
    public static string UnpinFeed(string name) => $"Odepnij kanał: {name}";
    public static string NoFeeds => "Nie znaleziono kanałów.";

    // Beiträge
    public static string LoadMore => "Wczytaj więcej";
    public static string NoPosts => "Nie znaleziono pasujących wpisów.";
    public static string NoPostsYet => "Na razie nie znaleziono pasujących wpisów.";
    public static string EndOfList => "To już wszystko.";
    public static string HiddenByFilter(int count) => $"Ukryte przez filtr języka: {count}.";
    public static string RepostedBy(string name) => $"Podane dalej przez: {name}";
    public static string ReplyTo(string name) => $"W odpowiedzi do: {name}";
    public static string OpenInBrowser => "otwórz w przeglądarce";
    public static string SensitiveMedia => "Ukryto wrażliwe multimedia";
    public static string VideoInBrowser => "Wideo: otwórz w przeglądarce, aby odtworzyć";
    public static string ImageWithoutDescription => "Obraz bez opisu";
    public static string Close => "Zamknij";
    public static string CloseHint => "Zamknij (Esc)";
    public static string ProfileUnavailable => "Nie udało się wczytać profilu.";
    public static string Now => "teraz";
    public static string Minutes(int count) => $"{count} min";
    public static string Hours(int count) => $"{count} godz.";

    // Neuer Beitrag
    public static string NewPost => "Nowy wpis";
    public static string WhatsUp => "Co leży Ci na sercu?";
    public static string Discard => "Odrzuć";
    public static string DiscardQuestion => "Odrzucić ten wpis? Tekst nie zostanie zapisany.";
    public static string SaveDraftQuestion => "Zapisać ten wpis jako szkic, aby dokończyć go później?";
    public static string SaveDraftMediaNote => "Zdjęcia i wideo nie są zapisywane w szkicu.";
    public static string RemoveLinkCard => "Usuń podgląd linku";
    public static string SaveDraft => "Zapisz szkic";
    public static string Drafts => "Szkice";
    public static string DraftsCount(int count) => $"Szkice ({count})";
    public static string DeleteAllDrafts => "Usuń wszystkie szkice";
    public static string DraftSaved => "Szkic został zapisany.";
    public static string AddImage => "Dodaj zdjęcia";
    public static string RemoveImage => "Usuń zdjęcie";
    public static string AltText => "ALT";
    public static string AltTextTitle => "Tekst alternatywny";
    public static string AltTextHint => "Opisz obraz dla osób, które go nie widzą.";
    public static string ImageUnreadable => "Nie można przygotować tego obrazu.";
    public static string ImagesMax => "Można dodać najwyżej 4 zdjęcia.";
    public static string Preparing => "Przygotowuję zdjęcia…";
    public static string VideoSoon => "Dodaj wideo (wkrótce)";
    public static string Appearance => "Wygląd";
    public static string Theme => "Motyw";
    public static string LikeWindows => "Jak w systemie Windows";
    public static string ThemeLight => "Jasny";
    public static string ThemeDark => "Ciemny";
    public static string AccentColor => "Kolor akcentu";
    public static string RestartNeeded => "Zmiany będą widoczne po ponownym uruchomieniu EUforii.";
    public static string RestartNow => "Uruchom ponownie";

    public static string Notifications => "Powiadomienia";
    public static string AllNotifications => "Wszystkie";
    public static string MentionsOnly => "Wzmianki";
    public static string NoNotifications => "Nie masz jeszcze powiadomień.";
    public static string SignInForNotifications => "Zaloguj się, aby zobaczyć powiadomienia.";
    public static string UnreadNotifications(int count) => $"Powiadomienia: {count} nowych";

    /// <summary>Wer etwas getan hat: "Anna", "Anna i Jan", "Anna i 3 inne osoby".</summary>
    public static string Who(IReadOnlyList<string> names) => names.Count switch
    {
        1 => names[0],
        2 => $"{names[0]} i {names[1]}",
        _ => $"{names[0]} i {Others(names.Count - 1)}",
    };

    private static string Others(int n) =>
        n == 1 ? "1 inna osoba" : n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14 ? $"{n} inne osoby" : $"{n} innych osób";

    /// <summary>Was geschehen ist, nach dem Namen; many für mehrere Personen.</summary>
    public static string NotificationText(string reason, bool many) => reason switch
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
    };

    public static string NotifyMe => "Powiadomienia o nowych wpisach";
    public static string NotifyOff => "Wyłączone";
    public static string NotifyPosts => "Nowe wpisy";
    public static string NotifyPostsAndReplies => "Nowe wpisy i odpowiedzi";
    public static string NotifyOn => "Powiadomienia o nowych wpisach są włączone";

    public static string Follow => "Obserwuj";
    public static string FollowBack => "Obserwuj również";
    public static string YouFollowThem => "Obserwujesz";
    public static string Unfollow => "Przestań obserwować";
    public static string FollowsYou => "Obserwuje Cię";
    public static string CopyProfileLink => "Kopiuj link do profilu";
    public static string CopyHandle => "Kopiuj nazwę użytkownika";
    public static string SearchTheirPosts => "Szukaj we wpisach";
    public static string BlockAccount => "Zablokuj konto";
    public static string UnblockAccount => "Odblokuj konto";
    public static string BlockQuestion(string name) => $"Zablokować konto {name}? Nie będziecie widzieć swoich wpisów ani się nawzajem obserwować.";
    public static string Blocked => "Zablokowano to konto.";
    public static string Copied => "Skopiowano.";

    public static string ShowWholeThread => "Pokaż cały wątek";

    public static string Moderation => "Moderacja";
    public static string AddToLists => "Dodaj do list";
    public static string ListsFor(string name) => $"Listy: {name}";
    public static string NoOwnLists => "Nie masz jeszcze żadnych list. Listy możesz tworzyć w aplikacji Bluesky.";
    public static string ModerationListShort => "moderacyjna";
    public static string ReportAccount => "Zgłoś konto";
    public static string ReportPost => "Zgłoś wpis";
    public static string ReportWhy => "Dlaczego to zgłaszasz? Zgłoszenie trafia do moderacji Bluesky.";
    public static string ReportSpam => "Spam";
    public static string ReportSpamHint => "Nadmierne wzmianki, odpowiedzi lub powtarzające się treści";
    public static string ReportViolation => "Naruszenie zasad";
    public static string ReportViolationHint => "Treści niezgodne z prawem lub warunkami korzystania";
    public static string ReportMisleading => "Wprowadzanie w błąd";
    public static string ReportMisleadingHint => "Podszywanie się, dezinformacja lub fałszywe twierdzenia";
    public static string ReportSexual => "Niechciane treści seksualne";
    public static string ReportSexualHint => "Nagość lub pornografia bez odpowiedniego oznaczenia";
    public static string ReportRude => "Nękanie lub obraźliwe zachowanie";
    public static string ReportRudeHint => "Groźby, nienawiść lub zastraszanie";
    public static string ReportOther => "Inny powód";
    public static string ReportOtherHint => "Coś, czego nie ma na liście";
    public static string ReportDetails => "Dodatkowe informacje (opcjonalnie)";
    public static string ReportSend => "Wyślij zgłoszenie";
    public static string ReportSent => "Dziękujemy, zgłoszenie zostało wysłane.";
    public static string ModerationLists => "Listy moderacyjne";
    public static string ModerationListsHint => "Subskrybowane listy, których członków wyciszasz lub blokujesz. Nowe listy można subskrybować w aplikacji Bluesky.";
    public static string NoModerationLists => "Nie subskrybujesz żadnych list moderacyjnych.";
    public static string ListMuted => "wyciszona";
    public static string ListBlocked => "zablokowana";
    public static string Unsubscribe => "Zrezygnuj";
    public static string ShowMedia => "Pokaż";
    public static string AdultContentTitle => "Treści dla dorosłych";
    public static string AllowAdultContent => "Zezwalaj na treści dla dorosłych";
    public static string AdultContentHint => "Bez tej zgody wpisy z nagością i treściami seksualnymi są zawsze ukryte. Ustawienia są zapisywane na Twoim koncie.";
    public static string Porn => "Pornografia";
    public static string PornHint => "Treści seksualne o charakterze jednoznacznym";
    public static string Sexual => "Treści o charakterze seksualnym";
    public static string SexualHint => "Nagość lub sugestywne treści, które nie są pornografią";
    public static string Nudity => "Nagość nieerotyczna";
    public static string NudityHint => "Na przykład sztuka albo edukacja";
    public static string GraphicMedia => "Drastyczne treści";
    public static string GraphicMediaHint => "Przemoc, krew, wypadki";
    public static string ModeShow => "Pokaż";
    public static string ModeWarn => "Ostrzegaj";
    public static string ModeHide => "Ukryj";
    public static string MutedWordsTitle => "Wyciszone słowa i tagi";
    public static string MutedWordsHint => "Wpisy z tymi słowami lub tagami nie pojawiają się na stronie głównej, w kanałach ani w wyszukiwaniu. Lista jest zapisywana na Twoim koncie, więc działa też w innych aplikacjach.";
    public static string MutedWordPlaceholder => "Słowo, wyrażenie lub #tag";
    public static string MuteInTextAndTags => "Tekst i tagi";
    public static string MuteInTagsOnly => "Tylko tagi";
    public static string MuteFor => "Na jak długo";
    public static string Forever => "Na zawsze";
    public static string For24Hours => "24 godziny";
    public static string For7Days => "7 dni";
    public static string For30Days => "30 dni";
    public static string Add => "Dodaj";
    public static string Remove => "Usuń";
    public static string NoMutedWords => "Nie wyciszono jeszcze żadnych słów.";
    public static string Until(DateTimeOffset at) => "do " + at.ToLocalTime().ToString("d MMMM yyyy, HH:mm", Culture);
    public static string Expired => "wygasło";
    public static string MutedAccounts => "Wyciszone konta";
    public static string MutedAccountsHint => "Wpisy tych kont nie są pokazywane. One o tym nie wiedzą.";
    public static string BlockedAccounts => "Zablokowane konta";
    public static string BlockedAccountsHint => "Zablokowane konta nie mogą odpowiadać na Twoje wpisy, wspominać Cię ani wchodzić z Tobą w interakcje.";
    public static string NoMutedAccounts => "Nie wyciszono żadnych kont.";
    public static string NoBlockedAccounts => "Nie zablokowano żadnych kont.";
    public static string SignInForModeration => "Zaloguj się, aby zarządzać moderacją.";
    public static string HideReposts => "Ukryj podania dalej";
    public static string ShowReposts => "Pokaż podania dalej";
    public static string RepostsHidden(string name) => $"Podania dalej konta {name} są ukryte.";

    public static string Comments => "Komentarze";
    public static string CommentsShowAs => "Pokazuj komentarze";
    public static string CommentTree => "Jako drzewo";
    public static string CommentTreeHint => "Odpowiedzi stoją pod komentarzem, na który odpowiadają, z wcięciem.";
    public static string CommentList => "Jako listę";
    public static string CommentListHint => "Wszystkie komentarze jeden pod drugim, od najstarszego. Przy odpowiedziach widać, do kogo są skierowane.";

    public static string Interactions => "Ustawienia interakcji";
    public static string InteractionsHint => "Te ustawienia obowiązują domyślnie dla nowych wpisów. W edytorze możesz je zmienić dla pojedynczego wpisu.";
    public static string WhoCanComment => "Kto może komentować";
    public static string Anyone => "Wszyscy";
    public static string Nobody => "Nikt";
    public static string YourFollowers => "Twoi obserwujący";
    public static string PeopleYouFollow => "Osoby, które obserwujesz";
    public static string PeopleYouMention => "Osoby, o których wspominasz";
    public static string FromYourLists => "Osoby z Twoich list";
    public static string NoLists => "Nie masz jeszcze żadnych list.";
    public static string AllowQuotes => "Zezwalaj na cytowanie wpisu";
    public static string AnyoneCanComment => "Wszyscy mogą komentować";
    public static string NobodyCanComment => "Nikt nie może komentować";
    public static string SomeCanComment => "Ograniczone komentarze";
    public static string NoQuotes => "bez cytowania";
    public static string Allowed => "Tak";
    public static string NotAllowed => "Nie";
    public static string AccentEuBlue => "Błękit europejski";
    public static string AccentBlue => "Niebieski";
    public static string AccentTeal => "Morski";
    public static string AccentGreen => "Zielony";
    public static string AccentGold => "Złoty";
    public static string AccentOrange => "Pomarańczowy";
    public static string AccentRed => "Czerwony";
    public static string AccentPink => "Różowy";
    public static string AccentViolet => "Fioletowy";
    public static string NoLanguage => "Nie określono";
    public static string AddVideo => "Dodaj wideo";
    public static string RemoveVideo => "Usuń wideo";
    public static string VideoTooLong => "Wideo może trwać najwyżej 3 minuty.";
    public static string VideoTooLarge => "Wideo może mieć najwyżej 100 MB.";
    public static string TrimVideo => "Przytnij wideo";
    public static string TrimHint => "Bluesky przyjmuje wideo do 3 minut i 100 MB. Wybierz fragment, a EUforia przygotuje go do wysłania. Oryginał pozostaje bez zmian.";
    public static string TrimStart => "Początek";
    public static string TrimEnd => "Koniec";
    public static string TrimLength(string length) => $"Długość: {length} (najwyżej 3:00)";
    public static string TrimQuality => "Jakość";
    public static string TrimAction => "Przytnij";
    public static string TrimFailed => "Nie udało się przyciąć wideo.";
    public static string TrimStillTooLarge => "Fragment jest nadal większy niż 100 MB. Wybierz krótszy fragment albo 720p.";
    public static string VideoUnreadable => "Nie można odczytać tego wideo.";
    public static string VideoLimit => "Dzienny limit wideo został osiągnięty. Spróbuj ponownie później.";
    public static string VideoFailed => "Nie udało się przetworzyć wideo.";
    public static string VideoUploading => "Przesyłam wideo…";
    public static string VideoProcessing(int percent) => $"Przetwarzam wideo… {percent}%";
    public static string GifSoon => "Dodaj GIF (wkrótce)";
    public static string Emoji => "Emoji";
    public static string EmojiHint => "Emoji (Win+.)";
    public static string Publish => "Opublikuj";
    public static string PublishHint => "Opublikuj (Ctrl+Enter)";
    public static string PostLanguage => "Język wpisu";
    public static string PostLanguageHint => "Język pomaga innym znaleźć Twój wpis i działa w filtrach języka.";
    public static string Published => "Wpis został opublikowany.";
    public static string ShowPost => "Pokaż";

    // Medien
    public static string MediaAndContent => "Multimedia i treści";
    public static string ExternalMedia => "Multimedia zewnętrzne";
    public static string ExternalMediaInfo => "Multimedia zewnętrzne mogą umożliwiać innym serwisom zbieranie informacji o Tobie i Twoim urządzeniu. Odtwarzacz łączy się z serwisem dopiero po naciśnięciu przycisku odtwarzania.";
    public static string EnablePlayersFor => "Włącz odtwarzacz dla";
    public static string Play(string service) => $"Odtwórz: {service}";

    // Aktionen
    public static string Post => "Wpis";
    public static string OpenPost => "otwórz wpis";
    public static string PostNotFound => "Ten wpis nie jest dostępny.";
    public static string PinnedPost => "Przypięty wpis";
    public static string Comment(long count) => $"Komentarze: {count}";
    public static string Like(long count) => $"Polub (polubienia: {count})";
    public static string Unlike(long count) => $"Cofnij polubienie (polubienia: {count})";
    public static string Repost(long count) => $"Podaj dalej (podane dalej: {count})";
    public static string UndoRepost(long count) => $"Cofnij podanie dalej (podane dalej: {count})";
    public static string Count(long count) => count switch
    {
        0 => "",
        < 10_000 => count.ToString("N0", Culture),
        < 1_000_000 => (count / 1000).ToString("N0", Culture) + " tys.",
        _ => (count / 1_000_000.0).ToString("0.#", Culture) + " mln",
    };
    public static string More => "Więcej";
    public static string CopyText => "Kopiuj tekst";
    public static string CopyLink => "Kopiuj link";
    public static string OpenInBrowserMenu => "Otwórz w przeglądarce";
    public static string HidePost => "Ukryj ten wpis";
    public static string PostHidden => "Wpis został ukryty.";
    public static string MuteAccount => "Wycisz konto";
    public static string UnmuteAccount => "Wyłącz wyciszenie konta";
    public static string AccountMuted(string name) => $"Wyciszono konto: {name}.";
    public static string Undo => "Cofnij";
    public static string PinToProfile => "Przypnij do profilu";
    public static string UnpinFromProfile => "Odepnij od profilu";
    public static string DeletePost => "Usuń wpis";
    public static string DeleteQuestion => "Czy na pewno usunąć ten wpis? Tego nie można cofnąć.";
    public static string Delete => "Usuń";
    public static string WriteReply => "Napisz komentarz";
    public static string CommentAction => "Skomentuj";
    public static string CommentPublished => "Komentarz został opublikowany.";
    public static string SendReply => "Odpowiedz";
    public static string ReplyLanguage => "Język komentarza";
    public static string RepliesDisabled => "Autor ograniczył możliwość komentowania.";
    public static string NoReplies => "Nie ma jeszcze komentarzy.";

    // Profil
    public static string OpenProfile(string name) => $"Otwórz profil: {name}";
    public static string ProfileCounts(long followers, long follows, long posts) =>
        string.Create(Culture, $"Obserwujący: {followers:N0} · Obserwowani: {follows:N0} · Wpisy: {posts:N0}");
    public static string ProfileNeedsSignIn => "Aby zobaczyć swój profil, zaloguj się.";

    // Suche
    public static string SearchPosts => "Szukaj wpisów";
    public static string SearchHint => "Szukaj słów, #hasztagów lub @osób. Obowiązuje Twój filtr języka.";
    public static string SearchNeedsSignIn => "Aby szukać, zaloguj się w ustawieniach.";

    // Einstellungen
    public static string Account => "Konto";
    public static string Handle => "Nazwa użytkownika";
    public static string HandleExample => "nazwa.eurosky.social lub nazwa.bsky.social";
    public static string SignInInfo => "Logujesz się w przeglądarce bezpośrednio u swojego dostawcy. EUforia nie widzi Twojego hasła. Może czytać wpisy oraz, gdy tego chcesz, polubić je, podawać dalej, komentować, wyciszać konta oraz usuwać Twoje wpisy i przypinać je do profilu.";
    public static string LanguagesTitle => "Języki";
    public static string About => "O aplikacji";
    public static string AboutText => "Lekki klient Eurosky i Bluesky";
    public static string FlagCredits => "Flagi:";
    public static string Version(string number) => $"Wersja {number}";
    public static string Privacy => "Ochrona danych";
    public static string Terms => "Warunki użytkowania";
    public static string Back => "Wstecz";
    public static string BackHint => "Wstecz (Alt+←)";
    public static string SignIn => "Zaloguj się";
    public static string SignOut => "Wyloguj się";
    public static string Cancel => "Anuluj";
    public static string NotSignedIn => "Niezalogowano";
    public static string SignedInVia(string host) => $"Zalogowano przez {host}";
    public static string LookingUpAccount => "Szukanie konta…";
    public static string ContinueInBrowser => "Zaloguj się w przeglądarce…";
    public static string PostLanguagesTitle => "Języki wpisów";
    public static string German => "Niemiecki";
    public static string Polish => "Polski";
    public static string PostsWithoutLanguage => "Wpisy bez podanego języka";
    public static string Show => "Pokazuj";
    public static string Hide => "Ukrywaj";

    // Seite im Browser nach der Anmeldung
    public static string BrowserDone => "Gotowe. Możesz zamknąć tę kartę i wrócić do EUforii.";

    // Fehler
    public static string NoConnection => "Brak połączenia z serwerem. Sprawdź połączenie z internetem.";
    public static string Timeout => "Serwer nie odpowiedział na czas.";
    public static string Unexpected(string message) => $"Nieoczekiwany błąd: {message}";
    public static string SessionExpired => "Twoja sesja wygasła. Zaloguj się ponownie w ustawieniach.";
    public static string HandleIncomplete => "Podaj pełną nazwę użytkownika, na przykład nazwa.eurosky.social.";
    public static string HandleNotFound(string handle) => $"Nie znaleziono nazwy {handle}.";
    public static string HandleNotLinked(string handle) => $"Nazwa {handle} nie jest prawidłowo powiązana z kontem.";
    public static string NoServer(string handle) => $"Dla {handle} nie podano serwera.";
    public static string ServerError(string code) => $"Serwer zgłosił błąd ({code}).";
    public static string SignInServerError(string code) => $"Serwer logowania zgłosił błąd ({code}).";
    public static string SignInMismatch => "Odpowiedź serwera nie pasuje do tego logowania. Spróbuj jeszcze raz.";
    public static string SignInCancelled => "Logowanie zostało anulowane.";
    public static string SignInRefused(string code) => $"Serwer odrzucił logowanie ({code}).";
    public static string SignInNoCode => "Serwer nie przesłał kodu logowania.";
    public static string SignInServerInconsistent => "Serwer logowania podaje sprzeczne dane.";
    public static string SignInServerAddress => "Serwer logowania podaje nieprawidłowy adres.";
    public static string OtherAccount => "Zalogowano się na inne konto niż podane.";
}
