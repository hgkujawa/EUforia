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
        Tools.Visibility = Source.CurrentDid is not null && News.LanguagesOf(App.Store.Settings.Languages).Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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

    private string chosenBefore = "";

    private static string Chosen => string.Join(",", News.OutletsFor(App.Store.Settings.Languages, App.Store.Settings));

    private void OnOutletsOpening(object sender, object e)
    {
        chosenBefore = Chosen;
        OutletList.Children.Clear();
        OutletList.Children.Add(new TextBlock { Text = Texts.NewsOutlets, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
        // In einem Sprach-Tab nur dessen Quellen, sonst alle.
        var languages = Languages.SelectedItem?.Tag is string only ? [only] : News.LanguagesOf(App.Store.Settings.Languages);
        foreach (var language in languages)
        {
            if (languages.Count > 1) OutletList.Children.Add(new TextBlock
            {
                Text = new PostLanguage(language).Name, Margin = new(0, 12, 0, 0), Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            foreach (var outlet in News.AllFor(language))
            {
                var box = new CheckBox { Content = outlet.Satire ? Texts.Satire(outlet.Name) : outlet.Name, IsChecked = News.IsChosen(outlet, App.Store.Settings) };
                box.Checked += (_, _) => App.Store.SaveSettings(News.Choose(App.Store.Settings, outlet, true));
                box.Unchecked += (_, _) => App.Store.SaveSettings(News.Choose(App.Store.Settings, outlet, false));
                OutletList.Children.Add(box);
            }
        }
    }

    // Erst beim Schließen neu laden, nicht nach jedem Haken.
    private void OnOutletsClosed(object sender, object e) { if (Chosen != chosenBefore) Load(); }

    private void Load()
    {
        loaded = DateTimeOffset.Now;
        var signedIn = Source.CurrentDid is not null;
        var settings = App.Store.Settings;
        var outlets = News.OutletsFor(Languages.SelectedItem?.Tag is string language ? [language] : settings.Languages, settings);
        var ready = signedIn && outlets.Count > 0;
        Hint.Text = signedIn ? News.LanguagesOf(settings.Languages).Count > 0 ? Texts.NoNewsOutlets : Texts.NoNewsForLanguages : Texts.SignInForNews;
        Hint.Visibility = ready ? Visibility.Collapsed : Visibility.Visible;
        Posts.Visibility = RefreshButton.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        if (!ready) { Posts.Start(null); return; }
        var reader = new NewsReader(outlets, Source.AuthorPostsAsync, () => App.Store.Settings);
        // Die Medien geben ihre Sprache oft nicht an, darum entscheidet das Konto und nicht der Sprachfilter.
        Posts.Start((_, ct) => reader.NextAsync(ct), filter: false);
    }
}
