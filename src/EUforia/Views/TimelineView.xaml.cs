using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Startseite: "Folge ich" und die angehefteten Feeds, jeder mit eigener Liste und Leseposition.</summary>
public sealed partial class TimelineView : Page
{
    private const string Following = "";
    private readonly Dictionary<string, PostListView> lists = [];
    private IReadOnlyList<PinnedFeed>? shownFeeds;
    private (string? Did, string Languages, string Filter) shown;
    private bool updating;
    private bool switched;
    // "Folge ich" lässt sich nebenbei abfragen. Feeds von Betreibern wählen dagegen bei jedem Abruf neu aus und merken sich,
    // was sie geliefert haben; dort zählt nur, wie alt die Liste ist.
    private static readonly TimeSpan CheckEvery = Source.QuickChecks ? TimeSpan.Zero : TimeSpan.FromMinutes(3), Stale = TimeSpan.FromMinutes(30);
    private DateTimeOffset checkedAt = DateTimeOffset.UtcNow;
    private bool checking;

    public TimelineView()
    {
        InitializeComponent();
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(Update);
        App.Store.SettingsChanged += Update;
    }

    private string SelectedFeed => Feeds.SelectedItem?.Tag as string ?? Following;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        ShowQuote();
        Update();
        _ = CheckAsync();
    }

    /// <summary>
    /// Regelmäßig und beim Zurückkehren zum Fenster: gibt es Neues? Wer gerade liest, bekommt einen Hinweis.
    /// Die Liste lädt nur dann von selbst neu, wenn sie ganz oben steht und das Fenster nicht benutzt wird.
    /// </summary>
    public async Task CheckAsync(bool arrived = false)
    {
        if (checking || shown.Did is null || !lists.TryGetValue(SelectedFeed, out var list) || NewButton.Visibility == Visibility.Visible) return;
        var feed = SelectedFeed;
        var stale = DateTimeOffset.UtcNow - list.LoadedAt > Stale;
        var found = stale && feed != Following;
        if (feed == Following)
        {
            if (DateTimeOffset.UtcNow - checkedAt < CheckEvery) return;
            checkedAt = DateTimeOffset.UtcNow;
            checking = true;
            try { found = await list.HasNewAsync(); }
            finally { checking = false; }
        }
        if (!found || feed != SelectedFeed || !lists.TryGetValue(feed, out var now) || now != list) return;
        var unused = arrived && stale || feed == Following && !App.IsActive;
        if (unused && list.IsAtTop && !PlayerHost.IsPlaying) await RefreshAsync();
        else ShowNew(true);
    }

    private void ShowNew(bool show)
    {
        NewText.Text = SelectedFeed == Following ? Texts.NewPosts : Texts.Refresh;
        AutomationProperties.SetName(NewButton, NewText.Text);
        NewButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnNew(object sender, RoutedEventArgs e) => await RefreshAsync();

    private void ShowQuote()
    {
        var quote = Quotes.ForDay(DateOnly.FromDateTime(DateTime.Now));
        QuoteText.Text = Texts.Quoted(quote.Text);
        QuoteAuthor.Text = "– " + quote.Author;
        var full = $"{Texts.Quoted(quote.Text)}\n– {quote.Author}, {quote.Work}";
        ToolTipService.SetToolTip(QuotePanel, full);
        AutomationProperties.SetName(QuotePanel, Texts.QuoteOfTheDay + ": " + full);
    }

    private void Update()
    {
        var settings = App.Store.Settings;
        var did = Source.CurrentDid;
        Welcome.Visibility = did is null ? Visibility.Visible : Visibility.Collapsed;
        Lists.Visibility = FeedBar.Visibility = RefreshButton.Visibility = did is null ? Visibility.Collapsed : Visibility.Visible;
        WelcomeText.Text = App.Account.PreviousHandle is null
            ? Texts.WelcomeText
            : Texts.WelcomeAgain;

        // Nur neu laden, wenn sich Konto oder Filter geändert haben, sonst bleibt die Leseposition erhalten.
        var next = (did, $"{string.Join(',', settings.Languages)}|{settings.ShowPostsWithoutLanguage}|{settings.ShowDates}", settings.LanguageFilter);
        if (next != shown)
        {
            // Kommen nur die Stummschaltungen vom Konto nach, während die Liste zu sehen ist, genügt es, Beiträge herauszunehmen.
            var refilter = IsLoaded && (next.did, next.Item2) == (shown.Did, shown.Languages);
            if (did != shown.Did) switched = true;
            shown = next;
            foreach (var (feed, list) in lists.ToList())
                if (refilter) list.Filter(settings); else Remove(feed);
        }
        ShowFeeds(settings.Feeds);
        ShowSelected();
    }

    private void ShowFeeds(IReadOnlyList<PinnedFeed> feeds)
    {
        if (!switched && shownFeeds is not null && shownFeeds.SequenceEqual(feeds)) return;
        // Beim Start und nach einem Kontowechsel dort weitermachen, wo man zuletzt war.
        var selected = shownFeeds is null || switched ? App.Store.Settings.LastFeed : SelectedFeed;
        shownFeeds = [.. feeds];
        switched = false;
        updating = true;
        Feeds.Items.Clear();
        Feeds.Items.Add(new() { Text = Texts.Following, Tag = Following });
        foreach (var feed in feeds) Feeds.Items.Add(new() { Text = feed.Name, Tag = feed.Uri });
        Feeds.SelectedItem = Feeds.Items.FirstOrDefault(i => (string)i.Tag == selected) ?? Feeds.Items[0];
        updating = false;
        if (selected != Following) DispatcherQueue.TryEnqueue(() => Feeds.SelectedItem?.StartBringIntoView());
        foreach (var gone in lists.Keys.Where(f => f != Following && feeds.All(p => p.Uri != f)).ToList()) Remove(gone);
    }

    private void ShowSelected()
    {
        ShowNew(false);
        if (shown.Did is null) return;
        var selected = SelectedFeed;
        if (!lists.ContainsKey(selected))
        {
            var list = lists[selected] = new() { Header = new ComposePrompt() };
            Lists.Children.Add(list);
            Load(selected);
        }
        foreach (var (feed, list) in lists) list.Visibility = feed == selected ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Load(string feed)
    {
        ShowNew(false);
        Func<string?, CancellationToken, Task<TimelinePage>> load = feed == Following ? Source.TimelineAsync : (cursor, ct) => Source.FeedAsync(feed, cursor, ct);
        // Auf der Startseite Kommentare unter ihrem Beitrag, nicht einzeln.
        lists[feed].Start(async (cursor, ct) => (await load(cursor, ct)).WithLatestComments());
    }

    /// <summary>Das Fenster kommt aus dem Infobereich zurück: Neues holen, aber niemandem die Leseposition nehmen.</summary>
    /// <returns>Wahr, wenn die sichtbare Liste weiter unten steht und deshalb unverändert blieb.</returns>
    public bool Return()
    {
        ShowQuote();
        // Die anderen Feeds laden erst wieder, wenn man sie auswählt.
        foreach (var (feed, list) in lists.ToList())
            if (feed != SelectedFeed && list.IsAtTop) Remove(feed);
        if (!lists.TryGetValue(SelectedFeed, out var shownList)) return false;
        if (!shownList.IsAtTop) return true;
        _ = RefreshAsync();
        return false;
    }

    public async Task RefreshAsync()
    {
        var offered = NewButton.Visibility == Visibility.Visible;
        ShowNew(false);
        if (!lists.TryGetValue(SelectedFeed, out var list)) return;
        var (feed, loaded) = (SelectedFeed, list.LoadedAt);
        await list.RefreshAsync();
        // Ohne Netz bleibt alles, wie es war, also auch das Angebot.
        if (offered && list.LoadedAt == loaded && feed == SelectedFeed) ShowNew(true);
    }

    private void Remove(string feed)
    {
        lists.Remove(feed, out var list);
        list!.Start(null);
        Lists.Children.Remove(list);
    }

    private void OnFeedSelected(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        if (updating) return;
        ShowSelected();
        // Ein Feed, der lange nicht dran war, zeigt sonst alte Beiträge.
        if (lists.TryGetValue(SelectedFeed, out var list) && list.IsAtTop && DateTimeOffset.UtcNow - list.LoadedAt > Stale) _ = RefreshAsync();
        sender.SelectedItem?.StartBringIntoView();
        if (App.Store.Settings.LastFeed != SelectedFeed) App.Store.SaveSettings(App.Store.Settings with { LastFeed = SelectedFeed });
    }

    private void OnRefresh(object sender, RoutedEventArgs e) { if (lists.ContainsKey(SelectedFeed)) Load(SelectedFeed); }

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSignIn();
}
