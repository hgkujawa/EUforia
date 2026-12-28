namespace EUforia.Core;

/// <summary>Sprache eines Beitrags; der Name folgt der Sprache der Oberfläche.</summary>
public sealed record PostLanguage(string Code)
{
    public string Name => PostLanguages.Names.TryGetValue(Code, out var names) ? Texts.L(names.Pl, names.De, names.En) : Texts.NoLanguage;
}

public static class PostLanguages
{
    /// <summary>Die 24 Amtssprachen der EU, mit Namen auf Polnisch, Deutsch und Englisch.</summary>
    internal static readonly Dictionary<string, (string Pl, string De, string En)> Names = new()
    {
        ["bg"] = ("Bułgarski", "Bulgarisch", "Bulgarian"),
        ["cs"] = ("Czeski", "Tschechisch", "Czech"),
        ["da"] = ("Duński", "Dänisch", "Danish"),
        ["de"] = ("Niemiecki", "Deutsch", "German"),
        ["el"] = ("Grecki", "Griechisch", "Greek"),
        ["en"] = ("Angielski", "Englisch", "English"),
        ["es"] = ("Hiszpański", "Spanisch", "Spanish"),
        ["et"] = ("Estoński", "Estnisch", "Estonian"),
        ["fi"] = ("Fiński", "Finnisch", "Finnish"),
        ["fr"] = ("Francuski", "Französisch", "French"),
        ["ga"] = ("Irlandzki", "Irisch", "Irish"),
        ["hr"] = ("Chorwacki", "Kroatisch", "Croatian"),
        ["hu"] = ("Węgierski", "Ungarisch", "Hungarian"),
        ["it"] = ("Włoski", "Italienisch", "Italian"),
        ["lt"] = ("Litewski", "Litauisch", "Lithuanian"),
        ["lv"] = ("Łotewski", "Lettisch", "Latvian"),
        ["mt"] = ("Maltański", "Maltesisch", "Maltese"),
        ["nl"] = ("Niderlandzki", "Niederländisch", "Dutch"),
        ["pl"] = ("Polski", "Polnisch", "Polish"),
        ["pt"] = ("Portugalski", "Portugiesisch", "Portuguese"),
        ["ro"] = ("Rumuński", "Rumänisch", "Romanian"),
        ["sk"] = ("Słowacki", "Slowakisch", "Slovak"),
        ["sl"] = ("Słoweński", "Slowenisch", "Slovenian"),
        ["sv"] = ("Szwedzki", "Schwedisch", "Swedish"),
    };

    /// <summary>Auswählbare Sprachen, nach dem Namen in der Sprache der Oberfläche sortiert.</summary>
    public static IReadOnlyList<PostLanguage> Available =>
        [.. Names.Keys.Select(c => new PostLanguage(c)).OrderBy(l => l.Name, StringComparer.Create(Texts.Culture, false))];

    /// <summary>Für neue Nutzer: Polnisch, Deutsch und Englisch.</summary>
    public static IReadOnlyList<string> Defaults { get; } = ["pl", "de", "en"];

    /// <summary>So viele Sprachen erlaubt Bluesky für einen Beitrag.</summary>
    public const int MaxPerPost = 3;

    /// <summary>Die Sprachen eines eigenen Beitrags: Kürzel mit Komma, leer für "nicht festgelegt".</summary>
    public static IReadOnlyList<string> Split(string codes) => [.. codes.Split(',', StringSplitOptions.RemoveEmptyEntries).Distinct().Take(MaxPerPost)];
}

/// <summary>Angehefteter Feed mit dem Namen und Bild vom Zeitpunkt des Anheftens.</summary>
public sealed record PinnedFeed(string Uri, string Name, Uri? Avatar)
{
    /// <summary>Der Feed "For You" von foryou.club, den auch mu anheftet: Beiträge, die Leuten mit ähnlichen Likes gefallen.</summary>
    public static PinnedFeed ForYou { get; } = new("at://did:plc:3guzzweuqraryl3rdkimjamk/app.bsky.feed.generator/for-you", "For You",
        new("https://cdn.bsky.app/img/avatar/plain/did:plc:3guzzweuqraryl3rdkimjamk/bafkreiff5zhxmc7fbx3a5snadgq2zrd6eoisoq4ewroh7wnjp6sd5eejsq"));
}

/// <summary>Fenster in nicht maximierter Größe, dazu ob es maximiert war.</summary>
public sealed record WindowBounds(int X, int Y, int Width, int Height, bool Maximized);

/// <summary>Ein Beitrag, der noch nicht veröffentlicht ist.</summary>
public sealed record Draft(string Text, string Language, DateTime Saved)
{
    /// <summary>Höchstens so viele Entwürfe, ältere fallen weg.</summary>
    public const int Max = 20;

    /// <summary>Für die Auswahl: die erste Zeile, gekürzt.</summary>
    public string Preview
    {
        get
        {
            var line = Text.Trim().Split('\r', '\n')[0].Trim();
            return line.Length > 60 ? line[..57].TrimEnd() + "…" : line;
        }
    }
}

/// <summary>Was zu einem Konto gehört und beim Kontowechsel mitwandert.</summary>
public sealed record AccountState(List<PinnedFeed> Feeds, List<Draft> Drafts, List<string> HiddenPosts)
{
    public List<MutedWord> MutedWords { get; init; } = [];
    public ContentFilters Content { get; init; } = new();
    public string LastFeed { get; init; } = "";
}

public sealed record AppSettings
{
    public List<string> Languages { get; init; } = [.. PostLanguages.Defaults];
    public bool ShowPostsWithoutLanguage { get; init; }

    /// <summary>Zuletzt eingefügte Emojis, das neueste zuerst.</summary>
    public List<string> RecentEmojis { get; init; } = [];

    /// <summary>Feeds neben "Folge ich", das immer als Erstes kommt.</summary>
    public List<PinnedFeed> Feeds { get; init; } = [PinnedFeed.ForYou];

    /// <summary>Bei Beiträgen, die älter als ein Tag sind, das Datum statt "3 Tage".</summary>
    public bool ShowDates { get; init; }

    /// <summary>Direkt hochgeladene Videos ohne Ton abspielen.</summary>
    public bool VideosMuted { get; init; }

    /// <summary>Hochgeladene Videos ohne Ton starten, sobald sie in der Mitte des Fensters stehen.</summary>
    public bool AutoplayVideos { get; init; } = true;

    /// <summary>Das Wetter in der rechten Spalte; aus, bis es jemand haben will, denn dafür fragt die App einen weiteren Dienst.</summary>
    public bool ShowWeather { get; init; }

    public WeatherPlace? WeatherPlace { get; init; }

    /// <summary>Schlagzeilen, Hashtags und aktivste Konten in der rechten Spalte.</summary>
    public bool ShowNews { get; init; } = true;

    public bool ShowTags { get; init; } = true;

    public bool ShowActiveAccounts { get; init; } = true;

    /// <summary>In der rechten Spalte zeigen, worüber auf Bluesky gerade am meisten geschrieben wird.</summary>
    public bool ShowTopics { get; init; } = true;

    /// <summary>In der rechten Spalte die Liste der aktivsten Konten aufgeklappt.</summary>
    public bool ActiveAccountsOpen { get; init; }

    /// <summary>Wie viel vom Video durch die Steuerleiste zu sehen ist, in Prozent. Mehr als 80 gibt es nicht, sonst wären die Knöpfe auf manchen Bildern unsichtbar.</summary>
    public int VideoBarTransparency { get; init; } = 50;

    /// <summary>Neue Mitteilungen auch als Benachrichtigung von Windows.</summary>
    public bool NotifyPosts { get; init; } = true;

    /// <summary>Neue Chatnachrichten auch als Benachrichtigung von Windows.</summary>
    public bool NotifyChats { get; init; } = true;

    /// <summary>Beim Schließen des Fensters im Infobereich weiterlaufen.</summary>
    public bool CloseToTray { get; init; } = true;

    /// <summary>Ob schon erklärt wurde, dass EUforia im Infobereich weiterläuft.</summary>
    public bool TrayExplained { get; init; }

    /// <summary>Der auf der Startseite zuletzt geöffnete Feed, leer für "Folge ich".</summary>
    public string LastFeed { get; init; } = "";

    /// <summary>Sprachen, mit denen eigene Beiträge gekennzeichnet werden: die zuletzt gewählten, siehe PostLanguages.Split.</summary>
    public string ReplyLanguage { get; init; } = "pl";

    /// <summary>Dienste, deren Medien nur im Browser geöffnet werden. Neue Dienste sind so von selbst erlaubt.</summary>
    public List<string> BlockedPlayers { get; init; } = [];

    /// <summary>Lage und Größe des Fensters beim letzten Schließen, in Bildschirmpixeln.</summary>
    public WindowBounds? Window { get; init; }

    /// <summary>Kommentare als Baum mit Antworten unter ihrem Kommentar, sonst als Liste nach Zeit.</summary>
    public bool CommentTree { get; init; } = true;

    /// <summary>Wer neue Beiträge kommentieren und zitieren darf, voreingestellt.</summary>
    public InteractionSettings Interactions { get; init; } = new();

    /// <summary>Quellen für "Aktuelles", die von der Voreinstellung abweichen: Konto und ob gewählt.</summary>
    public Dictionary<string, bool> NewsOutlets { get; init; } = [];

    /// <summary>"light", "dark" oder "black" (dunkel mit schwarzem Hintergrund), null wie in Windows.</summary>
    public string? Theme { get; init; }

    /// <summary>Sprache der Oberfläche: pl, de oder en.</summary>
    public string UiLanguage { get; init; } = "pl";

    /// <summary>Akzentfarbe als #RRGGBB, null wie in Windows.</summary>
    public string? Accent { get; init; }

    /// <summary>Gespeicherte Entwürfe, der neueste zuerst. Nur der Text und die Sprache, keine Bilder.</summary>
    public List<Draft> Drafts { get; init; } = [];

    public bool CanPlay(PlayerService service) => !BlockedPlayers.Contains(service.Id);

    public AppSettings AllowPlayer(PlayerService service, bool allow)
    {
        var others = BlockedPlayers.Where(id => id != service.Id);
        return this with { BlockedPlayers = [.. allow ? others : others.Append(service.Id)] };
    }

    /// <summary>Stummgeschaltete Wörter, zuletzt vom Konto geladen. Gespeichert werden sie bei Bluesky.</summary>
    public List<MutedWord> MutedWords { get; init; } = [];

    /// <summary>Filter für Inhalte für Erwachsene, zuletzt vom Konto geladen.</summary>
    public ContentFilters Content { get; init; } = new();

    /// <summary>Konten, deren Weitergaben die App in Listen nicht zeigt. Nur in EUforia.</summary>
    public List<string> HiddenReposters { get; init; } = [];

    /// <summary>Ob ein Beitrag wegen der Moderation nicht in Listen erscheint.</summary>
    public bool Mutes(Post post) =>
        (post.RepostedBy is { } by && HiddenReposters.Contains(by.Did)) || Content.ModeFor(post.Labels) == LabelMode.Hide
        || Core.MutedWords.Hides(post, MutedWords, DateTimeOffset.UtcNow);

    /// <summary>Einzeln ausgeblendete Beiträge, die neuesten zuletzt.</summary>
    public List<string> HiddenPosts { get; init; } = [];

    /// <summary>Zu welchem Konto Feeds, Entwürfe und ausgeblendete Beiträge oben gehören.</summary>
    public string? AccountDid { get; init; }

    /// <summary>Diese Werte der anderen gespeicherten Konten, nach DID.</summary>
    public Dictionary<string, AccountState> Accounts { get; init; } = [];

    public AppSettings Hide(string uri, bool hide)
    {
        var others = HiddenPosts.Where(u => u != uri);
        return this with { HiddenPosts = [.. (hide ? others.Append(uri) : others).TakeLast(1000)] };
    }

    /// <summary>Ändert sich nur, wenn Listen wegen der Sprach- oder Moderationsfilter neu geladen werden müssen.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string LanguageFilter => $"{string.Join(',', Languages)}|{ShowPostsWithoutLanguage}" +
        $"|{string.Join(',', MutedWords.Select(w => $"{w.Value}:{w.TagsOnly}:{w.Expires}"))}|{string.Join(',', HiddenReposters)}|{Content}";

    /// <summary>Prüft die Sprachangabe des Beitrags; "de-AT" zählt als "de".</summary>
    public bool Accepts(Post post) => post.Languages.Count == 0
        ? ShowPostsWithoutLanguage
        : post.Languages.Any(tag => Languages.Contains(tag.Split('-')[0], StringComparer.OrdinalIgnoreCase));
}
