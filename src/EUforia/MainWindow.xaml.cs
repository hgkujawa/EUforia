using System.Runtime.InteropServices;
using EUforia.Core;
using EUforia.Views;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Windows.Graphics;

namespace EUforia;

public sealed partial class MainWindow : Window
{
    // Ab diesen Fensterbreiten: Menü mit Text, rechte Spalte, linke Spalte. Darunter bleibt die Mitte mit Menü am unteren Rand.
    private const double FullMenuFrom = 1160;
    private const double RightColumnFrom = 1000;
    private const double LeftColumnFrom = 680;
    private const double CenterWidth = 600;

    private static readonly (string Title, string Glyph, Type View)[] Pages =
    [
        (Texts.Home, "\uE80F", typeof(TimelineView)),
        (Texts.Explore, "\uE721", typeof(SearchView)),
        (Texts.News, "\uE8A1", typeof(NewsView)),
        (Texts.Feeds, "\uE8FD", typeof(FeedSettingsView)),
        (Texts.Saved, "\uE734", typeof(SavedView)),
        (Texts.Notifications, "\uEA8F", typeof(NotificationsView)),
        (Texts.Chats, "\uE8BD", typeof(ChatsView)),
        (Texts.Profile, "\uE77B", typeof(ProfileView)),
        (Texts.Settings, "\uE713", typeof(SettingsView)),
    ];

    private readonly List<TextBlock> menuTexts = [];
    private readonly List<InfoBadge> badges = [];
    private readonly List<InfoBadge> chatBadges = [];
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? unreadTimer;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? updateTimer;
    private string? pendingSearch;
    private bool syncing;
    private TimelineView? home;
    private bool minimized;
    // Welcher Menüpunkt zu den Seiten im Verlauf gehört, damit die Markierung beim Zurückgehen mitwandert.
    private readonly Stack<int> menuHistory = [];
    private int shownMenu;

    public MainWindow()
    {
        InitializeComponent();
        if (App.Store.Settings.Theme == Appearance.Black)
        {
            SystemBackdrop = null;
            Root.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        }
        Views.MentionPopup.Attach(SearchBox);
        Views.PostListView.TopListChanged += ShowTop;
        // Ein Fenster aktualisiert x:Bind sonst erst beim Aktivieren, im Testmodus also nie.
        Bindings.Update();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        Appearance.ApplyTitleBar(this, App.Store.Settings);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "EUforia.ico"));
        SetInitialSize();

        foreach (var (title, glyph, _) in Pages)
        {
            SideMenu.Items.Add(MenuItem(title, glyph, withText: true));
            BottomMenu.Items.Add(MenuItem(title, glyph, withText: false));
        }
        // Auch bereits behandelte Ereignisse, denn das Menü links verschluckt das Mausrad sonst.
        Columns.AddHandler(UIElement.PointerWheelChangedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(OnWheel), true);
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(ShowAccount);
        App.Account.Changed += App.Actions.Clear;
        Composer.Closed += OnComposerClosed;
        ComposeLayer.KeyDown += OnComposeKey;
        Composer.AcceptDrops(ComposeLayer);
        ShowAccount();
        SideMenu.SelectedIndex = 0;
        // Neue Benachrichtigungen jede Minute nachsehen.
        unreadTimer = DispatcherQueue.CreateTimer();
        unreadTimer.Interval = Source.QuickChecks ? TimeSpan.FromSeconds(8) : TimeSpan.FromMinutes(1);
        unreadTimer.Tick += async (_, _) =>
        {
            Views.PostView.UpdateTimes();
            // Im Infobereich nicht; beim Zurückholen lädt die Startseite ohnehin neu.
            if (AppWindow.IsVisible && ContentFrame.Content == home && home is not null) _ = home.CheckAsync();
            await CheckUnreadAsync();
        };
        unreadTimer.Start();
        _ = CheckUnreadAsync();
        // Beim Start und danach alle zwölf Stunden im Store nachsehen.
        updateTimer = DispatcherQueue.CreateTimer();
        updateTimer.Interval = TimeSpan.FromHours(12);
        updateTimer.Tick += async (_, _) => await CheckUpdateAsync();
        updateTimer.Start();
        _ = CheckUpdateAsync();
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(async () => await CheckUnreadAsync());
        Activated += (_, e) =>
        {
            TaskbarBadge.Apply();
            // Neues, das kam, während die Seite offen, aber nicht zu sehen war.
            if (e.WindowActivationState != WindowActivationState.Deactivated && unread > 0 && ContentFrame.Content is NotificationsView page) page.Refresh();
            if (e.WindowActivationState == WindowActivationState.Deactivated) return;
            Views.PostView.UpdateTimes();
            if (ContentFrame.Content == home && home is not null) _ = home.CheckAsync();
        };
        // Auch wer das minimierte Fenster wieder öffnet, will Neues sehen.
        AppWindow.Changed += (_, _) =>
        {
            var now = App.IsMinimized;
            if (minimized && !now && AppWindow.IsVisible && ContentFrame.Content == home) home?.Arrive();
            minimized = now;
        };
        AppWindow.Closing += OnClosing;
        Closed += (_, _) => closed = true;
        App.Store.SettingsChanged += () => DispatcherQueue.TryEnqueue(() => { UpdateTray(); UpdateBadge(); });
        UpdateTray();
    }

    private void UpdateTray()
    {
        if (closed) return;
        // Testfenster nur auf Wunsch: --tray.
        if (App.Store.Settings.CloseToTray && (!Source.Demo || Environment.GetCommandLineArgs().Contains("--tray")))
            TrayIcon.Show(WinRT.Interop.WindowNative.GetWindowHandle(this), () => App.OpenFromOutside(null), () => DispatcherQueue.TryEnqueue(Quit));
        else TrayIcon.Remove();
    }

    // Das Kreuz versteckt das Fenster nur, solange das Symbol neben der Uhr zurückführt. Ohne Anmeldung gibt es nichts zu melden.
    private void OnClosing(AppWindow sender, AppWindowClosingEventArgs e)
    {
        SaveWindow();
        if (!TrayIcon.IsShown || App.Account.Session is null) return;
        e.Cancel = true;
        PlayerHost.StopAll();
        AppWindow.Hide();
        if (App.Store.Settings.TrayExplained) return;
        App.Store.SaveSettings(App.Store.Settings with { TrayExplained = true });
        Notifier.Show(new(Texts.StillRunning, Texts.StillRunningText, "euforia://", "tray"));
    }

    /// <summary>Die App wurde wieder aufgerufen: aus dem Infobereich, über ihr Symbol oder einen Hinweis.</summary>
    public void OnReturned()
    {
        RefreshUnread();
        switch (ContentFrame.Content)
        {
            case NotificationsView page: page.Refresh(); break;
            case ChatsView page: page.Refresh(); break;
        }
        // Ist gerade eine andere Seite offen, lädt die Startseite, sobald man zu ihr wechselt.
        if (ContentFrame.Content == home) home?.Arrive();
    }

    // Gezählt wird, was in den Einstellungen auch gemeldet wird.
    private void UpdateBadge()
    {
        if (!closed) TaskbarBadge.Set((App.Store.Settings.NotifyPosts ? unread : 0) + (App.Store.Settings.NotifyChats ? chatUnread : 0));
    }

    private void Quit()
    {
        if (AppWindow.IsVisible) SaveWindow();
        Close();
    }

    private int unread, chatUnread;
    private bool closed;

    private string? wordsFor;

    private async Task CheckUnreadAsync()
    {
        if (App.Account.Session is null && !Source.Demo) { SetUnread(0); SetChatUnread(0); wordsFor = null; return; }
        // Chats zuerst: die Seite der Mitteilungen beendet die Abfrage unten vorzeitig.
        try
        {
            var count = await ChatSource.UnreadAsync(default);
            SetChatUnread(count);
            await Notifier.CheckChatsAsync(count);
        }
        catch { }
        // Stummgeschaltete Wörter einmal je Anmeldung vom Konto holen; bis dahin gelten die gemerkten.
        if (!Source.Demo && wordsFor != App.Account.Session?.Did)
        {
            wordsFor = App.Account.Session?.Did;
            try { await Source.LoadMutedWordsAsync(default); }
            catch { wordsFor = null; }
        }
        // Auf der Seite selbst ist alles gesehen, solange man sie vor sich hat.
        if (ContentFrame.Content is NotificationsView && App.IsActive) return;
        try
        {
            var count = await Source.UnreadCountAsync(default);
            SetUnread(count);
            await Notifier.CheckPostsAsync(count);
        }
        catch { }
    }

    public void SetUnread(int count)
    {
        unread = count;
        UpdateBadge();
        if (count == 0) Notifier.Clear(Alerts.Posts);
        foreach (var badge in badges)
        {
            badge.Value = count;
            badge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        var index = Array.FindIndex(Pages, p => p.View == typeof(NotificationsView));
        foreach (var menu in new[] { SideMenu, BottomMenu })
            if (menu.Items[index] is ListViewItem item)
                AutomationProperties.SetName(item, count > 0 ? Texts.UnreadNotifications(count) : Texts.Notifications);
    }

    public void SetChatUnread(int count)
    {
        chatUnread = count;
        UpdateBadge();
        if (count == 0) Notifier.Clear(Alerts.Chats);
        foreach (var badge in chatBadges)
        {
            badge.Value = count;
            badge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        var index = Array.FindIndex(Pages, p => p.View == typeof(ChatsView));
        foreach (var menu in new[] { SideMenu, BottomMenu })
            if (menu.Items[index] is ListViewItem item)
                AutomationProperties.SetName(item, count > 0 ? Texts.UnreadChats(count) : Texts.Chats);
    }

    /// <summary>Zahlen im Menü sofort neu holen, etwa nachdem ein Chat gelesen wurde.</summary>
    public void RefreshUnread() => _ = CheckUnreadAsync();

    public void ShowChat(string id, string? draft = null)
    {
        if (ContentFrame.Content is ChatView shown && shown.Id == id && draft is null) return;
        ContentFrame.Navigate(typeof(ChatView), new ChatRequest(id, draft));
    }

    public void ShowNotifications() => Select(typeof(NotificationsView));

    public void ShowChats() => Select(typeof(ChatsView));

    public void ShowHome() => Select(typeof(TimelineView));

    public void ShowSignIn(bool adding = false)
    {
        Select(typeof(SettingsView));
        ContentFrame.Navigate(typeof(AccountSettingsView), adding);
    }

    /// <summary>Öffnet ein Profil als Unterseite, der Zurück-Knopf führt zur vorigen Seite.</summary>
    public void ShowProfile(string did)
    {
        if (ContentFrame.Content is ProfileView shown && shown.Did == did) return;
        ContentFrame.Navigate(typeof(ProfileView), did);
    }

    public void ShowWeather(WeatherPlace place)
    {
        if (ContentFrame.Content is not WeatherView) ContentFrame.Navigate(typeof(WeatherView), place);
    }

    public void ShowTopic(Topic topic) => ContentFrame.Navigate(typeof(TopicView), topic);

    public void ShowFeed(FeedInfo feed) => ContentFrame.Navigate(typeof(FeedView), feed);

    public void ShowStarterPack(StarterPack pack) => ContentFrame.Navigate(typeof(StarterPackView), pack);

    public void ShowPeople(PeopleRequest request) => ContentFrame.Navigate(typeof(PeopleView), request);

    /// <summary>Ob der Editor oder ein großes Bild über dem Inhalt liegt.</summary>
    public bool HasLayer => ComposeLayer.Visibility == Visibility.Visible || Viewer.IsOpen;

    private async Task CheckUpdateAsync()
    {
        if (!StoreUpdates.Available) return;
        try { if (await StoreUpdates.CheckAsync()) UpdateBar.IsOpen = true; }
        // Beim nächsten Mal wieder.
        catch (Exception) { }
    }

    private async void OnOpenStore(object sender, RoutedEventArgs e)
    {
        UpdateBar.IsOpen = false;
        await StoreUpdates.OpenStoreAsync();
    }

    public void ShowThread(string uri, bool reply)
    {
        if (ContentFrame.Content is ThreadView shown && shown.Uri == uri)
        {
            if (reply) shown.Comment();
            return;
        }
        ContentFrame.Navigate(typeof(ThreadView), new ThreadRequest(uri, reply));
    }

    public void ShowError(string message)
    {
        NoticeBar.Severity = InfoBarSeverity.Error;
        NoticeBar.Message = message;
        NoticeBar.ActionButton = null;
        NoticeBar.IsOpen = true;
    }

    public void ShowAction(string message, string? action, Func<Task>? run)
    {
        var button = action is null || run is null ? null : new Button { Content = action };
        if (button is not null) button.Click += async (_, _) =>
        {
            NoticeBar.IsOpen = false;
            try { await run!(); }
            catch (Exception e) { App.ShowError(e); }
        };
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            NoticeBar.Severity = InfoBarSeverity.Informational;
            NoticeBar.Message = message;
            NoticeBar.ActionButton = button;
            NoticeBar.IsOpen = true;
        });
    }

#if DEBUG
    public void ShowCompose(string typed)
    {
        ShowCompose();
        Composer.Type(typed);
    }
#endif

    public void ShowCompose(bool pickImages = false, Post? replyTo = null, Post? quote = null)
    {
        if (App.Account.Session is null) { ShowSignIn(); return; }
        if (ComposeLayer.Visibility == Visibility.Visible) return;
        ComposeLayer.Visibility = Visibility.Visible;
        Composer.Open(pickImages, replyTo, quote);
    }

    // Das Mausrad neben der mittleren Spalte rollt deren Inhalt, außer über einer Spalte, die selbst nicht ins Fenster passt.
    // Erledigt gemeldet, damit die rechte Spalte nicht von sich aus und zugleich durch OnWheel rollt; OnWheel bekommt es trotzdem.
    private void OnRightWheel(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e) => e.Handled = true;

    private void OnWheel(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        var x = e.GetCurrentPoint(CenterBorder).Position.X;
        if (x >= 0 && x <= CenterBorder.ActualWidth) return;
        var point = e.GetCurrentPoint(Columns).Properties;
        if (point.IsHorizontalMouseWheel) return;
        // Passt das Menü nicht ganz ins Fenster, rollt es selbst.
        if (x < 0 && e.GetCurrentPoint(LeftColumn).Position.X >= 0 && FindScroller(SideMenu) is not null) return;
        e.Handled = true;
        var right = e.GetCurrentPoint(RightColumn).Position.X;
        if (RightColumn.Visibility == Visibility.Visible && right >= 0 && right <= RightColumn.ActualWidth && RightScroller.ScrollableHeight > 0) ScrollRight(point.MouseWheelDelta);
        else ScrollCenter(point.MouseWheelDelta);
    }

    private void OnAdjustColumn(object sender, RoutedEventArgs e)
    {
        if (ContentFrame.Content is not Views.ColumnSettingsView) ContentFrame.Navigate(typeof(Views.ColumnSettingsView));
    }

    internal void ScrollRight(int delta) => Scroll(RightScroller, delta);

    private ScrollViewer? wheelTarget;
    private double wheelOffset;
    private long wheelAt;

    internal void ScrollCenter(int delta)
    {
        if (FindScroller(ContentFrame) is { } scroller) Scroll(scroller, delta);
    }

    private void Scroll(ScrollViewer scroller, int delta)
    {
        // Schnelles Drehen zählt vom Ziel der noch laufenden Bewegung aus weiter.
        var now = Environment.TickCount64;
        var from = scroller == wheelTarget && now - wheelAt < 300 ? wheelOffset : scroller.VerticalOffset;
        wheelTarget = scroller;
        wheelAt = now;
        wheelOffset = Math.Clamp(from - delta, 0, scroller.ScrollableHeight);
        scroller.ChangeView(null, wheelOffset, null);
    }

    // Der erste sichtbare Bereich, der sich senkrecht rollen lässt; Eingabefelder zählen nicht.
    private static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is TextBox or UIElement { Visibility: Visibility.Collapsed }) continue;
            if (child is ScrollViewer { ScrollableHeight: > 0 } found) return found;
            if (FindScroller(child) is { } inner) return inner;
        }
        return null;
    }

    private void OnComposerClosed() => ComposeLayer.Visibility = Visibility.Collapsed;

    /// <summary>Bilder oder ein Video, die man hier ablegt, öffnen den Editor gleich damit.</summary>
    public void ComposeFromDrops(UIElement area) => Composer.AcceptDrops(area, () => { ShowCompose(); return HasEditor; });

    private bool HasEditor => ComposeLayer.Visibility == Visibility.Visible;

    public Task ShowUploadsAsync(IReadOnlyList<ImageUpload> images, int index) => images.Count > 0 ? Viewer.ShowAsync(images, index) : Task.CompletedTask;

    public void ShowImages(IReadOnlyList<PostImage> images, int index) { if (images.Count > 0) Viewer.Show(images, index); }

    private void OnComposeKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Escape) return;
        e.Handled = true;
        Composer.Discard();
    }

    private void OnCompose(object sender, RoutedEventArgs e) => ShowCompose();

    public bool CanGoBack => ContentFrame.CanGoBack;

    public void GoBack()
    {
        if (ContentFrame.CanGoBack) ContentFrame.GoBack();
    }

    private void Select(Type view)
    {
        var index = Array.FindIndex(Pages, p => p.View == view);
        // Ist der Eintrag schon gewählt, meldet das Menü keine Änderung.
        if (SideMenu.SelectedIndex == index) Open(view);
        else SideMenu.SelectedIndex = index;
    }

    private void OnOwnProfile(object sender, RoutedEventArgs e) => Select(typeof(ProfileView));

    /// <summary>Alle gespeicherten Konten zum Wechseln, dazu hinzufügen und abmelden.</summary>
    private void OnAccountMenu(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedLeft };
        var active = App.Account.Session?.Did;
        foreach (var session in App.Account.SavedSessions.OrderBy(s => s.Handle))
        {
            var item = new ToggleMenuFlyoutItem { Text = "@" + session.Handle, IsChecked = session.Did == active };
            var did = session.Did;
            item.Click += (_, _) => App.SwitchAccount(did);
            menu.Items.Add(item);
        }
        if (menu.Items.Count > 0) menu.Items.Add(new MenuFlyoutSeparator());
        var add = new MenuFlyoutItem { Text = Texts.AddAccount, Icon = new FontIcon { Glyph = "\uE8FA" } };
        add.Click += (_, _) => ShowSignIn(adding: true);
        menu.Items.Add(add);
        if (App.Account.Session is { } current)
        {
            var signOut = new MenuFlyoutItem { Text = Texts.SignOutOf(current.Handle), Icon = new FontIcon { Glyph = "\uF3B1" } };
            signOut.Click += async (_, _) => { await App.SignOutAsync(); if (App.Account.Session is null) ShowSignIn(); else ShowHome(); };
            menu.Items.Add(signOut);
        }
        menu.ShowAt((FrameworkElement)sender);
    }

    private ListViewItem MenuItem(string title, string glyph, bool withText)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        if (title == Texts.Notifications || title == Texts.Chats)
        {
            // Die Zahl neuer Benachrichtigungen oder Nachrichten oben rechts am Symbol.
            var badge = new InfoBadge { Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, -6, -8, 0) };
            (title == Texts.Chats ? chatBadges : badges).Add(badge);
            content.Children.Add(new Grid { Children = { new FontIcon { Glyph = glyph, FontSize = 20 }, badge } });
        }
        else content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 20 });
        if (withText)
        {
            var text = new TextBlock { Text = title, FontSize = 16 };
            menuTexts.Add(text);
            content.Children.Add(text);
        }
        var item = new ListViewItem { Content = content, MinWidth = 48, MinHeight = 48, Padding = new(14, 0, 14, 0) };
        AutomationProperties.SetName(item, title);
        ToolTipService.SetToolTip(item, title);
        return item;
    }

    // Beide Menüs zeigen dieselben Einträge, je nach Breite ist nur eines sichtbar.
    private void OnMenuSelected(object sender, SelectionChangedEventArgs e)
    {
        var index = ((ListView)sender).SelectedIndex;
        if (syncing || index < 0) return;
        syncing = true;
        SideMenu.SelectedIndex = BottomMenu.SelectedIndex = index;
        syncing = false;

        Open(Pages[index].View);
    }

    // Ein Klick auf den schon gewählten Eintrag führt von einer Unterseite zurück zur ersten Ebene.
    private void OnMenuClicked(object sender, ItemClickEventArgs e)
    {
        var content = e.ClickedItem is ListViewItem item ? item.Content : e.ClickedItem;
        var menu = (ListView)sender;
        if (menu.SelectedItem is ListViewItem selected && ReferenceEquals(selected.Content, content) && !IsFirstLevel(Pages[menu.SelectedIndex].View))
            Open(Pages[menu.SelectedIndex].View);
    }

    private bool IsFirstLevel(Type view) =>
        ContentFrame.Content?.GetType() == view && ContentFrame.Content is not ProfileView { FromMenu: false };

    private void OnNavigated(object sender, NavigationEventArgs e)
    {
        if (e.Content is TimelineView start) home = start;
        NoticeBar.IsOpen = false;
        if (e.NavigationMode == NavigationMode.Back && menuHistory.TryPop(out var previous))
        {
            shownMenu = previous;
            syncing = true;
            SideMenu.SelectedIndex = BottomMenu.SelectedIndex = previous;
            syncing = false;
        }
        else
        {
            menuHistory.Push(shownMenu);
            shownMenu = SideMenu.SelectedIndex;
        }
        // Auf der Suchseite steht das Suchfeld in der Mitte.
        SearchBox.Visibility = e.SourcePageType == typeof(SearchView) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Open(Type view)
    {
        ContentFrame.Navigate(view, pendingSearch, new EntranceNavigationTransitionInfo());
        // Die Startseite ist der Anfang, von allen anderen Seiten führt ein Pfeil zurück.
        if (view == typeof(TimelineView))
        {
            ContentFrame.BackStack.Clear();
            menuHistory.Clear();
        }
        pendingSearch = null;
    }

    public void ShowSearch(string query)
    {
        pendingSearch = query;
        Select(typeof(SearchView));
    }

    private void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.QueryText)) return;
        pendingSearch = args.QueryText.Trim();
        sender.Text = "";
        Select(typeof(SearchView));
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => ApplyLayout(e.NewSize.Width);

    private void ApplyLayout(double width)
    {
        var fullMenu = width >= FullMenuFrom;
        var left = width >= LeftColumnFrom;

        LeftColumn.Visibility = Show(left);
        LeftColumn.Width = fullMenu ? 224 : 64;
        AccountText.Visibility = ComposeText.Visibility = Show(fullMenu);
        // Im schmalen Menü passt der Pfeil nicht neben das Bild, dann steht er darunter.
        Grid.SetRow(AccountMenuButton, fullMenu ? 0 : 1);
        Grid.SetColumn(AccountMenuButton, fullMenu ? 1 : 0);
        AccountMenuButton.HorizontalAlignment = fullMenu ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        ComposeButton.HorizontalAlignment = fullMenu ? HorizontalAlignment.Stretch : HorizontalAlignment.Center;
        foreach (var text in menuTexts) text.Visibility = Show(fullMenu);
        RightColumn.Visibility = Show(width >= RightColumnFrom);
        if (Views.PostListView.TopIsOutside != width >= RightColumnFrom)
        {
            Views.PostListView.TopIsOutside = width >= RightColumnFrom;
            Views.PostListView.TopList?.ShowTop();
            ShowTop();
        }
        BottomBar.Visibility = Show(!left);

        Center.Width = left ? new(CenterWidth) : new(1, GridUnitType.Star);
        OuterLeft.Width = OuterRight.Width = left ? new(1, GridUnitType.Star) : new(0);
        CenterBorder.BorderThickness = left ? new(1, 0, 1, 0) : new(0);

        static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowTop() =>
        TopButton.Visibility = Views.PostListView.TopIsOutside && Views.PostListView.TopList is not null ? Visibility.Visible : Visibility.Collapsed;

    private void OnTop(object sender, RoutedEventArgs e) => Views.PostListView.TopList?.ScrollToTop();

    public void RefreshAccount() => ShowAccount();

    private async void ShowAccount()
    {
        var session = App.Account.Session;
        Avatar.ProfilePicture = null;
        Avatar.DisplayName = AccountName.Text = session?.Handle ?? "";
        AccountHandle.Text = session is null ? Texts.NotSignedIn : "@" + session.Handle;
        AccountName.Visibility = ComposeButton.Visibility = BottomCompose.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        if (session is null) return;
        if (await App.TryGetProfileAsync() is not { } profile || App.Account.Session?.Did != session.Did) return;
        Avatar.DisplayName = profile.Name;
        AccountName.ShowText(profile.Name);
        if (profile.Avatar is not null) Avatar.ProfilePicture = new BitmapImage(profile.Avatar) { DecodePixelWidth = 80 };
    }

    private void SetInitialSize()
    {
        // AppWindow rechnet in echten Pixeln, das Layout in skalierten.
        var scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96.0;
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var size = new SizeInt32(Math.Min((int)(1240 * scale), area.Width), Math.Min((int)(900 * scale), area.Height));
        var presenter = AppWindow.Presenter as OverlappedPresenter;
        if (presenter is not null)
        {
            presenter.PreferredMinimumWidth = (int)(380 * scale);
            presenter.PreferredMinimumHeight = (int)(480 * scale);
        }

        // Zuletzt benutzte Lage, solange sie noch auf einem angeschlossenen Bildschirm liegt.
        var saved = Source.Demo ? null : App.Store.Settings.Window;
        if (saved is { Width: > 0, Height: > 0 }
            && DisplayArea.GetFromRect(new(saved.X, saved.Y, saved.Width, saved.Height), DisplayAreaFallback.None) is not null)
        {
            AppWindow.MoveAndResize(new(saved.X, saved.Y, saved.Width, saved.Height));
            // Maximieren zeigt das Fenster sofort, beim leisen Start also erst später.
            if (saved.Maximized && Autostart.Hidden) maximizeLater = true;
            else if (saved.Maximized) presenter?.Maximize();
        }
        else
        {
            AppWindow.MoveAndResize(new(area.X + (area.Width - size.Width) / 2, area.Y + (area.Height - size.Height) / 2, size.Width, size.Height));
        }

        normalBounds = new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        if (Source.Demo) return;
        AppWindow.Changed += (_, change) =>
        {
            if ((change.DidPositionChange || change.DidSizeChange) && presenter?.State == OverlappedPresenterState.Restored)
                normalBounds = new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height);
        };
    }

    private bool maximizeLater;

    /// <summary>Holt das Maximieren nach, wenn das Fenster nach einem leisen Start zum ersten Mal erscheint.</summary>
    public void RestoreMaximized()
    {
        if (!maximizeLater) return;
        maximizeLater = false;
        (AppWindow.Presenter as OverlappedPresenter)?.Maximize();
    }

    private void SaveWindow()
    {
        if (Source.Demo) return;
        var bounds = new WindowBounds(normalBounds.X, normalBounds.Y, normalBounds.Width, normalBounds.Height,
            AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized });
        if (bounds != App.Store.Settings.Window) App.Store.SaveSettings(App.Store.Settings with { Window = bounds });
    }

    // Größe vor dem Maximieren, damit das Fenster danach wieder so erscheint.
    private Windows.Graphics.RectInt32 normalBounds;

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);
}
