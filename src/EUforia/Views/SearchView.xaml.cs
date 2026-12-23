using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Suche mit drei Tabs: Beiträge, Hashtags und Personen.</summary>
public sealed partial class SearchView : Page
{
    private string query = "";
    private (string Query, string? Did, string? Filter) shownPosts, shownPeople;

    public SearchView()
    {
        InitializeComponent();
        Tabs.SelectedItem = Tabs.Items[0];
        MentionPopup.Attach(SearchBox);
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(Update);
        App.Store.SettingsChanged += Update;
    }

    private SearchTab Tab => (SearchTab)Math.Max(0, Tabs.Items.IndexOf(Tabs.SelectedItem));

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        // Beim Zurückgehen gilt die zuletzt eingegebene Suche, nicht die ursprüngliche.
        if (e.NavigationMode != NavigationMode.Back && e.Parameter is string text)
        {
            SearchBox.Text = query = text;
            Tabs.SelectedItem = Tabs.Items[(int)(SearchQuery.TabFor(text) ?? SearchTab.Posts)];
        }
        Update();
    }

    private void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        query = args.QueryText.Trim();
        shownPosts = shownPeople = default;
        // Ohne "#" oder "@" bleibt der gewählte Tab.
        if (SearchQuery.TabFor(query) is { } tab) Tabs.SelectedItem = Tabs.Items[(int)tab];
        Update();
    }

    private void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs e) => Update();

    private void Update()
    {
        var did = Source.CurrentDid;
        var people = Tab == SearchTab.People;
        var text = did is null ? "" : SearchQuery.For(Tab, query);
        Hint.Text = did is null ? Texts.SearchNeedsSignIn : Texts.SearchHint;
        Hint.Visibility = text.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
        People.Visibility = people ? Visibility.Visible : Visibility.Collapsed;
        Posts.Visibility = people ? Visibility.Collapsed : Visibility.Visible;
        // Beide Listen bleiben stehen, damit der Wechsel zwischen den Tabs nichts neu lädt.
        if (people)
        {
            var next = (text, did, (string?)null);
            if (next == shownPeople) return;
            shownPeople = next;
            People.Start(text.Length > 0 ? (cursor, ct) => Source.FindPeopleAsync(text, cursor, ct) : null);
        }
        else
        {
            var next = (text, did, App.Store.Settings.LanguageFilter);
            if (next == shownPosts) return;
            shownPosts = next;
            Posts.Start(text.Length > 0 ? (cursor, ct) => Source.SearchAsync(text, cursor, ct) : null);
        }
    }
}
