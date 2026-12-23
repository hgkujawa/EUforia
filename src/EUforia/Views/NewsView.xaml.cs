using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Nachrichten der hinterlegten Medien in den Sprachen der Timeline, einfach untereinander.</summary>
public sealed partial class NewsView : Page
{
    private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(10);

    private string shown = "";
    private DateTimeOffset loaded;
    private bool filling;

    public NewsView() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var wanted = $"{Source.CurrentDid} {string.Join(",", App.Store.Settings.Languages)}";
        // Nach dem Lesen eines Beitrags geht es an derselben Stelle weiter.
        if (wanted == shown && (e.NavigationMode == NavigationMode.Back || DateTimeOffset.Now - loaded < Fresh)) return;
        shown = wanted;
        filling = true;
        Languages.Items.Clear();
        var languages = News.LanguagesOf(App.Store.Settings.Languages);
        Languages.Items.Add(new SelectorBarItem { Text = Texts.AllNews });
        foreach (var language in languages) Languages.Items.Add(new SelectorBarItem { Text = new PostLanguage(language).Name, Tag = language });
        Languages.SelectedItem = Languages.Items[0];
        LanguageBar.Visibility = languages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        filling = false;
        Load();
    }

    private void OnLanguage(SelectorBar sender, SelectorBarSelectionChangedEventArgs e) { if (!filling) Load(); }

    private void OnRefresh(object sender, RoutedEventArgs e) => Load();

    private void Load()
    {
        loaded = DateTimeOffset.Now;
        var signedIn = Source.CurrentDid is not null || Source.Demo;
        var outlets = News.OutletsFor(Languages.SelectedItem?.Tag is string language ? [language] : App.Store.Settings.Languages);
        var ready = signedIn && outlets.Count > 0;
        Hint.Text = signedIn ? Texts.NoNewsForLanguages : Texts.SignInForNews;
        Hint.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        Posts.Visibility = RefreshButton.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        if (!ready) { Posts.Start(null); return; }
        var reader = new NewsReader(outlets, Source.AuthorPostsAsync, () => App.Store.Settings);
        // Die Medien geben ihre Sprache oft nicht an, darum entscheidet das Konto und nicht der Sprachfilter.
        Posts.Start((_, ct) => reader.NextAsync(ct), filter: false);
    }
}
