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
        MentionPopup.Attach(SearchBox);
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
        _ = ShowAccountsAsync(canSearch ? text : "");
    }

    // Passende Konten über den Beiträgen, etwa bei der Suche nach einem Namen oder Handle.
    private async Task ShowAccountsAsync(string text)
    {
        Posts.Header = null;
        // Mit "from:" oder "#" sucht man Beiträge, nicht Konten.
        var name = text.TrimStart('@');
        if (name.Length < 2 || name.StartsWith('#') || name.Contains(':')) return;
        IReadOnlyList<Profile> found;
        try { found = await Handles.SearchAsync(name, default); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { return; }
        if (text != query || found.Count == 0) return;
        var panel = new StackPanel
        {
            Padding = new(16, 12, 16, 12), Spacing = 4, BorderThickness = new(0, 0, 0, 1),
            BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
        };
        panel.Children.Add(new TextBlock { Text = Texts.Accounts, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new(0, 0, 0, 4) });
        foreach (var profile in found)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
            row.Children.Add(new PersonPicture
            {
                Width = 40, Height = 40, DisplayName = profile.Name,
                ProfilePicture = profile.Avatar is null ? null : new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(profile.Avatar) { DecodePixelWidth = 80 },
            });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(new TextBlock { Text = profile.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            names.Children.Add(new TextBlock
            {
                Text = "@" + profile.Handle, TextTrimming = TextTrimming.CharacterEllipsis,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
            row.Children.Add(names);
            var button = new Button
            {
                Content = row, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new(0), Padding = new(4),
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, profile.Name + ", @" + profile.Handle);
            var did = profile.Did;
            button.Click += (_, _) => App.ShowProfile(did);
            panel.Children.Add(button);
        }
        Posts.Header = panel;
    }
}
