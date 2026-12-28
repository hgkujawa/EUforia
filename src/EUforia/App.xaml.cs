using System.Net;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Windows.System;

namespace EUforia;

public partial class App : Application
{
    private static MainWindow? window;

    public static LocalStore Store { get; } = new();

    public static Account Account { get; } = new(new HttpClient(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = TimeSpan.FromSeconds(30),
        DefaultRequestHeaders = { { "User-Agent", "EUforia/1.5.0" } },
    }, Store);

    public static PostActions Actions { get; } = new(Source.Writer, Source.ResolveHandleAsync);

    public App()
    {
        var link = LinkFromStart();
        if (!SingleInstance.Claim(link, quiet: Autostart.StartedByWindows)) Environment.Exit(0);
        startLink = link;
#if DEBUG
        // Für Oberflächentests: --lang de|en.
        if (Source.Demo && Environment.GetCommandLineArgs() is var langArgs && langArgs.Zip(langArgs.Skip(1)).FirstOrDefault(p => p.First == "--lang").Second is { } lang)
            Store.SaveSettings(Store.Settings with { UiLanguage = lang });
#endif
#if DEBUG
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--last-feed")) Store.SaveSettings(Store.Settings with { Feeds = [PinnedFeed.ForYou], LastFeed = PinnedFeed.ForYou.Uri });
#endif
        Texts.Use(Store.Settings.UiLanguage);
        // Feeds, Entwürfe und ausgeblendete Beiträge des aktiven Kontos, auch nach einem Wechsel; vor allen Seiten.
        Store.UseAccount(Account.Session?.Did);
        Account.Changed += () => Store.UseAccount(Account.Session?.Did);
        // Auch eingebaute Texte wie "Schließen" in der Sprache der App statt der von Windows.
        Microsoft.Windows.Globalization.ApplicationLanguages.PrimaryLanguageOverride = Texts.Culture.Name;
        // Design und Akzentfarbe gelten für die ganze App und lassen sich nur beim Start festlegen.
#if DEBUG
        // Für Oberflächentests: --theme light|dark|black und --accent #RRGGBB.
        var args = Environment.GetCommandLineArgs();
        string? Arg(string name) => args.Zip(args.Skip(1)).FirstOrDefault(p => p.First == name).Second;
        if (Source.Demo && (Arg("--theme") is not null || Arg("--accent") is not null))
            Store.SaveSettings(Store.Settings with { Theme = Arg("--theme"), Accent = Arg("--accent") });
        // --languages en,de für den Sprachfilter.
        if (Source.Demo && Arg("--languages") is { } codes) Store.SaveSettings(Store.Settings with { Languages = [.. codes.Split(',')] });
#endif
        if (Store.Settings.Theme == "light") RequestedTheme = ApplicationTheme.Light;
        if (Store.Settings.Theme is "dark" or Appearance.Black) RequestedTheme = ApplicationTheme.Dark;
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Erst hier sind die Ressourcen der App verfügbar, und noch vor dem ersten Fenster.
        Appearance.ApplyAccent(Resources, Store.Settings.Accent);
        if (Store.Settings.Theme == Appearance.Black) Appearance.ApplyBlack(Resources);
        window = new MainWindow();
        window.Closed += (_, _) =>
        {
            // Zeitgeber laufen noch kurz weiter, wenn das Fenster schon weg ist. Ein Zugriff darauf würde die App abstürzen lassen.
            TaskbarBadge.Set(0);
            window = null;
            TrayIcon.Remove();
            SingleInstance.Release();
        };
        SingleInstance.Listen(OpenFromOutside);
        // Ohne Symbol neben der Uhr käme niemand an das versteckte Fenster heran.
        var hidden = Autostart.Hidden && TrayIcon.IsShown;
#if DEBUG
        // Für automatische Prüfungen: hinter allen Fenstern und ohne den Tastaturfokus zu nehmen.
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--background"))
        {
            if (!hidden) window.AppWindow.Show(activateWindow: false);
            if (!hidden) window.AppWindow.MoveInZOrderAtBottom();
            // Tests dürfen nie den Fokus bekommen, sonst landen Eingaben des Benutzers im Testfenster.
            var handle = (nint)window.AppWindow.Id.Value;
            // --taskbar lässt das Symbol in der Taskleiste, das sonst fehlt.
            if (!Environment.GetCommandLineArgs().Contains("--taskbar")) SetWindowLongPtr(handle, -20, GetWindowLongPtr(handle, -20) | 0x08000000); // WS_EX_NOACTIVATE
            Views.MentionPopup.IgnoreFocus = true;
            // --profile <Handle> öffnet gleich ein Profil.
            var cli = Environment.GetCommandLineArgs();
            // --size 1920x1080 für Store-Screenshots, in Bildschirmpixeln.
            if (Array.IndexOf(cli, "--size") is var sz and >= 0 && sz + 1 < cli.Length
                && cli[sz + 1].Split('x') is [var w, var h] && int.TryParse(w, out var width) && int.TryParse(h, out var height))
                window.AppWindow.Resize(new(width, height));
            if (startLink is not null) window.DispatcherQueue.TryEnqueue(() => Open(startLink));
            // --thread <at-Adresse> öffnet gleich einen Beitrag mit Kommentaren.
            if (Array.IndexOf(cli, "--thread") is var th and >= 0 && th + 1 < cli.Length) { var uri = cli[th + 1]; window.DispatcherQueue.TryEnqueue(() => ShowThread(uri)); }
            if (Array.IndexOf(cli, "--profile") is var at and >= 0 && at + 1 < cli.Length) { var actor = cli[at + 1]; window.DispatcherQueue.TryEnqueue(() => ShowProfile(actor)); }
            if (Array.IndexOf(cli, "--search") is var se and >= 0 && se + 1 < cli.Length) { var text = cli[se + 1]; window.DispatcherQueue.TryEnqueue(() => ShowSearch(text)); }
            // --wheel dreht nach dem Laden am Mausrad.
            if (cli.Contains("--wheel"))
                window.DispatcherQueue.TryEnqueue(async () => { await Task.Delay(5000); for (var i = 0; i < 40; i++) { window.ScrollCenter(-120); await Task.Delay(30); } });
            if (cli.Contains("--wheel-right"))
                window.DispatcherQueue.TryEnqueue(async () => { await Task.Delay(9000); for (var i = 0; i < 6; i++) { window.ScrollRight(-120); await Task.Delay(30); } });
            // --late-words: Stummschaltungen kommen wie vom Konto erst nach der Liste an.
            if (cli.Contains("--late-words"))
                window.DispatcherQueue.TryEnqueue(async () => { await Task.Delay(8000); Store.SaveSettings(Store.Settings with { MutedWords = [new("die", false)] }); });
            // --notify zeigt nach einigen Sekunden zwei Hinweise von Windows.
            if (cli.Contains("--notify"))
                window.DispatcherQueue.TryEnqueue(async () =>
                {
                    await Task.Delay(6000);
                    foreach (var alert in Alerts.ForChats((await ChatSource.ConversationsAsync(false, null, default)).Items, Source.CurrentDid, default)) Notifier.Show(alert);
                });
            // --compose <Text> öffnet den Editor, als hätte man den Text gerade getippt.
            if (Array.IndexOf(cli, "--compose") is var co and >= 0 && co + 1 < cli.Length) { var typed = cli[co + 1]; window.DispatcherQueue.TryEnqueue(() => window.ShowCompose(typed)); }
            return;
        }
#endif
        if (hidden) return;
        window.Activate();
        window.RestoreMaximized();
        if (startLink is not null) window.DispatcherQueue.TryEnqueue(() => Open(startLink));
    }

    private readonly string? startLink;

    // Nur im Paket: Windows startet die App auch für Adressen mit euforia://.
    private static string? LinkFromStart()
    {
#if STORE
        try
        {
            if (Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs() is
                { Kind: Microsoft.Windows.AppLifecycle.ExtendedActivationKind.Protocol, Data: Windows.ApplicationModel.Activation.IProtocolActivatedEventArgs { Uri: { } uri } })
                return AppLinks.Parse(uri.OriginalString) is null ? null : uri.OriginalString;
        }
        catch (Exception) { }
#endif
#if DEBUG
        // --open euforia://… im Demo-Modus.
        var args = Environment.GetCommandLineArgs();
        if (Source.Demo && Array.IndexOf(args, "--open") is var at and >= 0 && at + 1 < args.Length) return args[at + 1];
#endif
        return null;
    }

#if DEBUG
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint window, int index);

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);
#endif

    /// <summary>Holt das Fenster nach vorn und zeigt, was die Adresse nennt: ein weiterer Start, ein Link oder ein Hinweis von Windows.</summary>
    public static void OpenFromOutside(string? link) => window?.DispatcherQueue.TryEnqueue(() => { BringToFront(); Open(link); });

    public static void BringToFront()
    {
        if (window is null) return;
        var minimized = window.AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized };
#if DEBUG
        // Testfenster kommen zurück, ohne den Fokus zu nehmen.
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--background"))
        {
            if (!window.AppWindow.IsVisible) window.AppWindow.Show(false);
            if (minimized) ((Microsoft.UI.Windowing.OverlappedPresenter)window.AppWindow.Presenter).Restore(false);
            window.OnReturned();
            return;
        }
#endif
        if (!window.AppWindow.IsVisible) window.AppWindow.Show(true);
        if (minimized) ((Microsoft.UI.Windowing.OverlappedPresenter)window.AppWindow.Presenter).Restore(true);
        window.RestoreMaximized();
        window.Activate();
        SetForegroundWindow(WindowHandle);
        window.OnReturned();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    /// <summary>Ob man EUforia gerade benutzt.</summary>
    public static bool IsActive => !IsMinimized && GetForegroundWindow() == WindowHandle;

    public static void SetFullScreen(bool on) => window?.AppWindow.SetPresenter(
        on ? Microsoft.UI.Windowing.AppWindowPresenterKind.FullScreen : Microsoft.UI.Windowing.AppWindowPresenterKind.Default);

    public static void ShowHome() => window?.ShowHome();

    public static void ShowSignIn(bool adding = false) => window?.ShowSignIn(adding);

    /// <summary>Follower eines Kontos oder wem es folgt.</summary>
    /// <param name="known">Personen aus der Mitteilung; sie stehen oben, auch wenn die öffentliche Liste sie auslässt.</param>
    public static void ShowReactions(string postUri, bool reposts, IReadOnlyList<Actor> known) =>
        window?.ShowPeople(new("", Texts.Reactions, reposts) { PostUri = postUri, Known = known });

    public static void ShowOwnFollowers()
    {
        if (Source.CurrentDid is { } did) window?.ShowPeople(new(did, Texts.YourFollowers, false));
    }

    public static void ShowWeather(WeatherPlace place) => window?.ShowWeather(place);

    public static void ShowTopic(Topic topic) => window?.ShowTopic(topic);

    public static void ShowFeed(FeedInfo feed) => window?.ShowFeed(feed);

    public static void ShowStarterPack(StarterPack pack) => window?.ShowStarterPack(pack);

    public static void ShowPeople(Profile profile, bool follows) => window?.ShowPeople(new(profile.Did, profile.Name, follows));

    public static bool IsClosed => window is null;

    /// <summary>Minimiert, im Infobereich oder schon geschlossen: Dann gibt es nichts zu laden oder abzuspielen.</summary>
    public static bool IsMinimized => window is null || window.AppWindow?.IsVisible == false || window.AppWindow?.Presenter is Microsoft.UI.Windowing.OverlappedPresenter { State: Microsoft.UI.Windowing.OverlappedPresenterState.Minimized };

    /// <summary>Minimiert, oder Editor und Bildansicht liegen über dem Inhalt.</summary>
    public static bool IsCovered => IsMinimized || window?.HasLayer == true;

    /// <summary>Öffnet, was eine Webseite über euforia:// zeigen möchte.</summary>
    public static void Open(string? link)
    {
        if (AppLinks.Parse(link) is not { } target) return;
        if (target.Kind == AppLinks.Kind.Hashtag) ShowSearch("#" + target.Value);
        else if (target.Kind == AppLinks.Kind.Notifications) window?.ShowNotifications();
        else if (target.Kind == AppLinks.Kind.Chats) window?.ShowChats();
        else if (target.Kind == AppLinks.Kind.Chat) ShowChat(target.Value);
        else if (target.Kind == AppLinks.Kind.Post) ShowThread(target.Value);
        else ShowProfile(target.Value);
    }

    public static void ShowProfile(string did) => window?.ShowProfile(did);

    /// <summary>Sucht in der App, etwa nach einem angeklickten Hashtag.</summary>
    public static void ShowSearch(string query) => window?.ShowSearch(query);

    /// <summary>Öffnet die Unterhaltung zu einem Beitrag, auf Wunsch gleich im Eingabefeld.</summary>
    public static void ShowThread(string uri, bool reply = false) => window?.ShowThread(uri, reply);

    public static void ShowError(Exception e) => window?.ShowError(Describe(e));

    /// <summary>Hinweis mit der Möglichkeit, das Geschehene zurückzunehmen.</summary>
    public static void ShowUndo(string message, Func<Task> undo) => window?.ShowAction(message, Texts.Undo, undo);

    public static void ShowNotice(string message) => window?.ShowAction(message, null, null);

    public static void ShowNotice(string message, string action, Action run) =>
        window?.ShowAction(message, action, () => { run(); return Task.CompletedTask; });

    public static nint WindowHandle => window is null ? 0 : WinRT.Interop.WindowNative.GetWindowHandle(window);

    /// <summary>Startet EUforia neu, etwa nach einer Änderung des Designs.</summary>
    public static void Restart()
    {
        // Sonst hielte sich der neue Start für einen zweiten.
        SingleInstance.Release();
        TrayIcon.Remove();
#if STORE
        // Im Paket startet Windows die App neu; ein direkter Start der EXE hätte keine Paketidentität.
        Microsoft.Windows.AppLifecycle.AppInstance.Restart("");
        return;
#endif
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!)
        {
            Arguments = string.Join(' ', Autostart.OwnArguments.Select(a => $"\"{a}\"")),
            UseShellExecute = false,
        });
        window?.Close();
    }

    public static void ShowCompose(bool pickImages = false, Post? replyTo = null, Post? quote = null) => window?.ShowCompose(pickImages, replyTo, quote);

    /// <summary>Zahl der neuen Benachrichtigungen im Menü.</summary>
    public static void SetUnread(int count) => window?.SetUnread(count);

    public static void RefreshUnread() => window?.RefreshUnread();

    public static void ShowChat(string id) => window?.ShowChat(id);

    /// <summary>Öffnet den Chat mit einer Person, legt ihn bei Bedarf an; draft steht dann schon im Eingabefeld.</summary>
    public static async Task<bool> ShowChatWithAsync(string did, string? draft = null)
    {
        try
        {
            if (!await ChatSource.CanMessageAsync(did, default)) { window?.ShowError(Texts.CannotMessage); return false; }
            window?.ShowChat((await ChatSource.ConversationWithAsync(did, default)).Id, draft);
            return true;
        }
        catch (Exception e) { window?.ShowError(Describe(e)); return false; }
    }

    /// <summary>Wer Feedback per Chat bekommt.</summary>
    public const string FeedbackHandle = "euforia.eurosky.social";

    public const string FeedbackMail = "mail@rentenbaer.de";

    /// <summary>Erste Zeile jeder Rückmeldung: Version der App und von Windows, damit Fehler nachvollziehbar sind.</summary>
    public static string FeedbackHeader =>
        $"EUforia {typeof(App).Assembly.GetName().Version!.ToString(3)}, Windows {Environment.OSVersion.Version}, {System.Runtime.InteropServices.RuntimeInformation.OSArchitecture}";

    public static async Task SendFeedbackByChatAsync()
    {
        if (Account.Session is null && !Source.Demo) { ShowSignIn(); return; }
        var did = Source.Demo ? "did:plc:demofeedback" : await Source.ResolveHandleAsync(FeedbackHandle);
        if (did is null) { window?.ShowError(Texts.CannotMessage); return; }
        await ShowChatWithAsync(did, FeedbackHeader + "\n");
    }

    public static async Task SendFeedbackByMailAsync() =>
        await OpenAsync(new($"mailto:{FeedbackMail}?subject={Uri.EscapeDataString(Texts.FeedbackSubject)}&body={Uri.EscapeDataString(FeedbackHeader + "\n\n")}"));

    /// <summary>Zeigt Bilder groß in der App, beginnend mit dem angeklickten.</summary>
    public static void ComposeFromDrops(UIElement area) => window?.ComposeFromDrops(area);

    /// <summary>Bilder aus dem Editor groß ansehen, bevor sie verschickt werden.</summary>
    public static Task ShowUploadsAsync(IReadOnlyList<ImageUpload> images, int index) => window?.ShowUploadsAsync(images, index) ?? Task.CompletedTask;

    public static void ShowImages(IReadOnlyList<PostImage> images, int index) => window?.ShowImages(images, index);

    public static bool CanGoBack => window?.CanGoBack == true;

    public static void GoBack() => window?.GoBack();

    /// <summary>Meldet das aktive Konto ab und verwirft, was nur zu ihm gehörte.</summary>
    public static async Task SignOutAsync()
    {
        var did = Account.Session?.Did;
        var done = Account.SignOutAsync();
        if (did is not null) Store.ForgetAccount(did);
        await done;
    }

    /// <summary>Wechselt das Konto und zeigt dessen Startseite.</summary>
    public static void SwitchAccount(string did)
    {
        Account.SwitchTo(did);
        if (Account.Session is null) window?.ShowSignIn(); else window?.ShowHome();
    }

    /// <summary>Zeigt Name und Bild des Kontos neu, etwa nach dem Bearbeiten des Profils.</summary>
    public static void RefreshAccount() => window?.RefreshAccount();

    /// <summary>Name und Bild des Kontos. Ohne sie geht es auch, Verbindungsfehler meldet schon die Startseite.</summary>
    public static async Task<Profile?> TryGetProfileAsync()
    {
        try { return await Source.OwnProfileAsync(); }
        catch (Exception e) when (e is EUforiaException or HttpRequestException or OperationCanceledException or System.Text.Json.JsonException) { return null; }
    }

    /// <summary>Öffnet nur Webadressen: Links in Beiträgen stammen von Fremden.</summary>
    public static async Task OpenAsync(Uri uri)
    {
        if (uri.Scheme is "https" or "http") await Launcher.LaunchUriAsync(uri);
    }

    public static string Describe(Exception e) => e switch
    {
        EUforiaException => e.Message,
        HttpRequestException => Texts.NoConnection,
        TaskCanceledException => Texts.Timeout,
        _ => Texts.Unexpected(e.Message),
    };
}
