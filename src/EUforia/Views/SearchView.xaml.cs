using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed partial class SearchView : Page
{
    private string query = "";
    private (string Query, string? Did, string? Filter) shown = ("", null, null);

    public SearchView()
    {
        InitializeComponent();
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(Update);
        App.Store.SettingsChanged += Update;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        // Beim Zurückgehen gilt die zuletzt eingegebene Suche, nicht die ursprüngliche.
        if (e.NavigationMode != NavigationMode.Back && e.Parameter is string text) SearchBox.Text = query = text;
        Update();
    }

    private void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        query = args.QueryText.Trim();
        shown = default;
        Update();
    }

    private void Update()
    {
        var next = (query, Source.CurrentDid, App.Store.Settings.LanguageFilter);
        var canSearch = next.CurrentDid is not null && query.Length > 0;
        Hint.Text = next.CurrentDid is null ? Texts.SearchNeedsSignIn
            : Texts.SearchHint;
        Hint.Visibility = canSearch ? Visibility.Collapsed : Visibility.Visible;
        if (next == shown) return;
        shown = next;
        var text = query;
        Posts.Start(canSearch ? (cursor, ct) => Source.SearchAsync(text, cursor, ct) : null);
    }
}
