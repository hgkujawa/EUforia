using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Profil mit Beiträgen: aus dem Menü das eigene, mit einer DID als Parameter das eines anderen Kontos.</summary>
public sealed partial class ProfileView : Page
{
    // Der zuletzt gewählte Tab, damit man nach dem Lesen einer Unterhaltung wieder dort landet.
    private static (string? Did, ProfileTab Tab) last;

    private ProfileTab shownTab;
    private bool profileLoaded;

    public ProfileView() => InitializeComponent();

    /// <summary>Das eigene Profil als Menüseite, nicht über einen Beitrag geöffnet.</summary>
    public bool FromMenu { get; private set; }

    public string? Did { get; private set; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        FromMenu = e.Parameter is not string;
        Did = e.Parameter as string ?? Source.CurrentDid;
        // Links nennen oft den Namen statt der DID; das eigene Profil soll man auch dann erkennen.
        if ((Source.Demo ? Source.DemoSession : App.Account.Session) is { } session && string.Equals(Did, session.Handle, StringComparison.OrdinalIgnoreCase)) Did = session.Did;
        if (e.NavigationMode == NavigationMode.Back && last.Did == Did) shownTab = last.Tab;
        App.Account.Changed += OnAccountChanged;
        Load();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        App.Account.Changed -= OnAccountChanged;
        Posts.Start(null);
    }

    private void OnAccountChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        if (!FromMenu || Did == Source.CurrentDid) return;
        Did = Source.CurrentDid;
        shownTab = ProfileTab.Posts;
        Load();
    });

    private void Load()
    {
        SignedOut.Visibility = Did is null ? Visibility.Visible : Visibility.Collapsed;
        Posts.Visibility = Did is null ? Visibility.Collapsed : Visibility.Visible;
        Details.Visibility = Visibility.Collapsed;
        if (Did is not { } did) { Posts.Start(null); return; }
        Tabs.SelectedItem = Tabs.Items[(int)shownTab];
        profileLoaded = false;
        LoadPosts(did);
    }

    private void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        var tab = (ProfileTab)Math.Max(0, Tabs.Items.IndexOf(Tabs.SelectedItem));
        if (tab == shownTab || Did is not { } did) return;
        shownTab = tab;
        LoadPosts(did);
    }

    private void LoadPosts(string did)
    {
        var tab = shownTab;
        last = (did, tab);
        Offers.Children.Clear();
        Offers.Visibility = Visibility.Collapsed;
        Posts.EmptyText = tab switch { ProfileTab.Feeds => Texts.NoFeeds, ProfileTab.StarterPacks => Texts.NoStarterPacks, _ => null };
        // Das Profil gehört zum ersten Laden, so gibt es bei Fehlern nur eine Meldung und "Mehr laden" versucht beides erneut.
        Posts.Start(async (cursor, ct) =>
        {
            if (!profileLoaded)
            {
                var profile = await Source.ProfileAsync(did, ct);
                ct.ThrowIfCancellationRequested();
                Show(profile);
                profileLoaded = true;
            }
            if (tab is ProfileTab.Feeds or ProfileTab.StarterPacks)
            {
                List<UIElement> rows = tab == ProfileTab.Feeds
                    ? [.. (await Handles.FeedsOfAsync(did, ct)).Select(f => FeedRow.Create(f, () => { }))]
                    : [.. (await Handles.StarterPacksOfAsync(did, ct)).Select(FeedRow.Create)];
                ct.ThrowIfCancellationRequested();
                Offers.Children.Clear();
                foreach (var row in rows) Offers.Children.Add(row);
                if (rows.Count > 0) (Offers.Visibility, Posts.EmptyText) = (Visibility.Visible, "");
                return new([], null);
            }
            return await Source.ProfilePostsAsync(did, tab, cursor, ct);
            // Die eigenen Beiträge sieht man immer alle, bei anderen gilt der Sprachfilter.
        }, filter: did != Source.CurrentDid);
    }

    private void Show(Profile profile)
    {
        Banner.Source = profile.Banner is null ? null : new BitmapImage(profile.Banner);
        Avatar.DisplayName = profile.Name;
        DisplayName.ShowText(profile.Name);
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 176 };
        Handle.Text = "@" + profile.Handle + (profile.Pronouns.Length > 0 ? " · " + profile.Pronouns : "");
        Description.Blocks.Clear();
        var paragraph = new Microsoft.UI.Xaml.Documents.Paragraph();
        RichText.Fill(paragraph.Inlines, Facets.Split(profile.Description));
        Description.Blocks.Add(paragraph);
        RichText.UnderlineOnHover(Description);
        Description.Visibility = profile.Description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ShowLinks(profile.Links);
        ShowCounts(profile);
        shownProfile = profile;
        // Ohne Bild gibt es nichts zu vergrößern.
        BannerButton.IsHitTestVisible = BannerButton.IsTabStop = profile.Banner is not null;
        AvatarButton.IsHitTestVisible = AvatarButton.IsTabStop = profile.Avatar is not null;
        // Knöpfe nur bei fremden Profilen und wenn man angemeldet ist.
        var other = profile.Did.Length > 0 && profile.Did != Source.CurrentDid && Source.CurrentDid is not null;
        own = profile.Did.Length > 0 && profile.Did == Source.CurrentDid;
        Actions.Visibility = other || own ? Visibility.Visible : Visibility.Collapsed;
        FeedsTab.Visibility = profile.FeedCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        PacksTab.Visibility = profile.StarterPackCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        LikesTab.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        EditButton.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
        FollowsYou.Visibility = other && profile.FollowsYou ? Visibility.Visible : Visibility.Collapsed;
        ShowRelation();
        Details.Visibility = Visibility.Visible;
    }

    private void OnBanner(object sender, RoutedEventArgs e) => ShowLarge(shownProfile?.Banner, Texts.ProfileBanner);

    private void OnAvatar(object sender, RoutedEventArgs e) => ShowLarge(shownProfile?.Avatar, Texts.ProfilePicture);

    private void ShowLarge(Uri? picture, string what)
    {
        if (picture is not null) App.ShowImages([new(picture, picture, $"{what}: {shownProfile!.Name}")], 0);
    }

    // Follower und Gefolgte führen zur jeweiligen Liste.
    private void ShowCounts(Profile profile)
    {
        Counts.Inlines.Clear();
        Add(Texts.FollowersCount(profile.Followers), false);
        Counts.Inlines.Add(new Run { Text = " · " });
        Add(Texts.FollowingCount(profile.Follows), true);
        Counts.Inlines.Add(new Run { Text = " · " + Texts.PostsCount(profile.Posts) });

        void Add(string text, bool follows)
        {
            var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None, Inlines = { new Run { Text = text } } };
            link.Click += (_, _) => App.ShowPeople(profile, follows);
            Counts.Inlines.Add(link);
        }
    }

    private async void OnEdit(object sender, RoutedEventArgs e) => await EditAsync();

    private async Task EditAsync()
    {
        if (shownProfile is not { } profile) return;
        if (!await ProfileEditor.EditAsync(this, profile)) return;
        // Der Server braucht einen Moment, bis das geänderte Profil überall ankommt.
        if (!Source.Demo) await Task.Delay(1500);
        App.RefreshAccount();
        Load();
    }

    private async void OnMessage(object sender, RoutedEventArgs e)
    {
        if (shownProfile is not { } profile) return;
        MessageButton.IsEnabled = false;
        await App.ShowChatWithAsync(profile.Did);
        MessageButton.IsEnabled = true;
    }

    private Profile? shownProfile;
    private bool own;
    private bool relating;

    private void ShowRelation()
    {
        if (shownProfile is not { } profile) return;
        BellButton.Visibility = !own && (profile.CanSubscribe || Source.Demo) && profile.BlockUri is null ? Visibility.Visible : Visibility.Collapsed;
        ShowBell(profile.Subscription);
        FollowButton.Visibility = MessageButton.Visibility = !own && profile.BlockUri is null ? Visibility.Visible : Visibility.Collapsed;
        FollowButton.Content = profile.YouFollow ? Texts.YouFollowThem : profile.FollowsYou ? Texts.FollowBack : Texts.Follow;
        FollowButton.Style = profile.YouFollow ? null : (Style)Application.Current.Resources["AccentButtonStyle"];
        var hint = profile.YouFollow ? Texts.Unfollow : (string)FollowButton.Content;
        ToolTipService.SetToolTip(FollowButton, hint);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(FollowButton, hint);
    }

    private async void OnFollow(object sender, RoutedEventArgs e)
    {
        if (shownProfile is not { } profile || relating) return;
        relating = true;
        try
        {
            shownProfile = profile.YouFollow
                ? await Do(App.Actions.UnrelateAsync(profile.FollowUri!), profile with { FollowUri = null, Followers = profile.Followers - 1 })
                : profile with { FollowUri = await App.Actions.RelateAsync("app.bsky.graph.follow", profile.Did), Followers = profile.Followers + 1 };
            ShowCounts(shownProfile);
            ShowRelation();
        }
        catch (Exception ex) { App.ShowError(ex); }
        finally { relating = false; }
    }

    private static async Task<Profile> Do(Task task, Profile after) { await task; return after; }

    // Das Menü richtet sich nach dem aktuellen Stand: stumm oder nicht, blockiert oder nicht.
    private void OnMoreOpening(object? sender, object e)
    {
        MoreMenu.Items.Clear();
        if (shownProfile is not { } profile) return;
        Add(Texts.CopyProfileLink, "\uE71B", () => Copy($"https://bsky.app/profile/{profile.Handle}"));
        Add(Texts.CopyHandle, "\uE8C8", () => Copy("@" + profile.Handle));
        Add(Texts.SearchTheirPosts, "\uE721", () => App.ShowSearch($"from:{profile.Handle} "));
        MoreMenu.Items.Add(new MenuFlyoutSeparator());
        // Im eigenen Profil: nur kopieren, suchen und Listen.
        if (own)
        {
            Add(Texts.AddToLists, "\uE710", () => ModerationDialogs.ShowListsAsync(this, profile));
            return;
        }
        var hidden = App.Store.Settings.HiddenReposters.Contains(profile.Did);
        Add(hidden ? Texts.ShowReposts : Texts.HideReposts, "\uE8EE", () =>
        {
            var others = App.Store.Settings.HiddenReposters.Where(d => d != profile.Did);
            App.Store.SaveSettings(App.Store.Settings with { HiddenReposters = [.. hidden ? others : others.Append(profile.Did)] });
            if (!hidden) App.ShowNotice(Texts.RepostsHidden(profile.Name), Texts.Undo, () =>
                App.Store.SaveSettings(App.Store.Settings with { HiddenReposters = [.. App.Store.Settings.HiddenReposters.Where(d => d != profile.Did)] }));
        });
        var muted = App.Actions.IsMuted(profile.Did, profile.IsMuted);
        Add(muted ? Texts.UnmuteAccount : Texts.MuteAccount, "\uE74F", async () =>
        {
            await App.Actions.MuteAccountAsync(profile.Did, !muted);
            shownProfile = profile with { IsMuted = !muted };
            if (!muted) App.ShowUndo(Texts.AccountMuted(profile.Name), () => App.Actions.MuteAccountAsync(profile.Did, false));
        });
        Add(Texts.AddToLists, "\uE710", () => ModerationDialogs.ShowListsAsync(this, profile));
        Add(profile.BlockUri is null ? Texts.BlockAccount : Texts.UnblockAccount, "\uE8F8", async () =>
        {
            if (profile.BlockUri is { } block)
            {
                await App.Actions.UnrelateAsync(block);
                shownProfile = profile with { BlockUri = null };
            }
            else
            {
                if (!await Confirm.AskAsync(this, Texts.BlockAccount, Texts.BlockQuestion(profile.Name), Texts.BlockAccount)) return;
                shownProfile = profile with { BlockUri = await App.Actions.RelateAsync("app.bsky.graph.block", profile.Did) };
                App.ShowNotice(Texts.Blocked, Texts.Undo, async () =>
                {
                    if (shownProfile?.BlockUri is not { } uri) return;
                    await App.Actions.UnrelateAsync(uri);
                    shownProfile = shownProfile with { BlockUri = null };
                    ShowRelation();
                });
            }
            ShowRelation();
        });
        Add(Texts.ReportAccount, "\uE7C1", () => ModerationDialogs.ReportAsync(this, Texts.ReportAccount, profile.Did, null));
    }

    private void Add(string text, string glyph, Func<Task> action)
    {
        var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
        item.Click += async (_, _) =>
        {
            try { await action(); }
            catch (Exception ex) { App.ShowError(ex); }
        };
        MoreMenu.Items.Add(item);
    }

    private void Add(string text, string glyph, Action action) => Add(text, glyph, () => { action(); return Task.CompletedTask; });

    private static void Copy(string text)
    {
        var data = new Windows.ApplicationModel.DataTransfer.DataPackage();
        data.SetText(text);
        Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(data);
    }

    private void ShowBell(ActivitySubscription subscription)
    {
        NotifyOff.IsChecked = subscription == ActivitySubscription.None;
        NotifyPosts.IsChecked = subscription == ActivitySubscription.Posts;
        NotifyAll.IsChecked = subscription == ActivitySubscription.PostsAndReplies;
        var on = subscription != ActivitySubscription.None;
        BellIcon.Foreground = on ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"] : null;
        if (!on) BellIcon.ClearValue(FontIcon.ForegroundProperty);
        var hint = on ? Texts.NotifyOn : Texts.NotifyMe;
        ToolTipService.SetToolTip(BellButton, hint);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BellButton, hint);
    }

    private async void OnNotify(object sender, RoutedEventArgs e)
    {
        if (shownProfile is not { } profile) return;
        var wanted = sender == NotifyAll ? ActivitySubscription.PostsAndReplies : sender == NotifyPosts ? ActivitySubscription.Posts : ActivitySubscription.None;
        if (wanted == profile.Subscription) return;
        ShowBell(wanted);
        try
        {
            await Source.SubscribeAsync(profile.Did, wanted);
            shownProfile = profile with { Subscription = wanted };
        }
        catch (Exception ex)
        {
            ShowBell(profile.Subscription);
            App.ShowError(ex);
        }
    }

    private void ShowLinks(IReadOnlyList<ProfileLink> links)
    {
        Links.Blocks.Clear();
        Links.Visibility = links.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var paragraph = new Paragraph();
        foreach (var link in links)
        {
            if (paragraph.Inlines.Count > 0) paragraph.Inlines.Add(new Run { Text = "    " });
            if (link.Icon is not null)
            {
                var icon = new Image { Source = new BitmapImage(link.Icon) { DecodePixelWidth = 32 }, Width = 16, Height = 16, Margin = new(0, 0, 6, -3) };
                paragraph.Inlines.Add(new InlineUIContainer { Child = icon });
            }
            var hyperlink = new Hyperlink { UnderlineStyle = UnderlineStyle.None };
            // Geschützte Leerzeichen, damit ein Titel nicht umbrochen wird.
            hyperlink.Inlines.AddText(link.Title.Replace(' ', '\u00A0'));
            hyperlink.Click += async (_, _) => await App.OpenAsync(link.Uri);
            // Den Titel wählt der Inhaber frei, deshalb zeigt der Hinweis die echte Adresse.
            ToolTipService.SetToolTip(hyperlink, link.Uri.ToString());
            paragraph.Inlines.Add(hyperlink);
        }
        Links.Blocks.Add(paragraph);
    }

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSignIn();
}
