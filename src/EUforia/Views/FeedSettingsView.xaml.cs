using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Feeds der Startseite: angeheftete lösen, neue suchen und anheften.</summary>
public sealed partial class FeedSettingsView : Page
{
    private IReadOnlyList<FeedInfo> found = [];
    private CancellationTokenSource loading = new();

    public FeedSettingsView()
    {
        InitializeComponent();
        Discover.Visibility = Source.CurrentDid is null ? Visibility.Collapsed : Visibility.Visible;
        ShowPinned();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await FindAsync("");

    protected override void OnNavigatedFrom(NavigationEventArgs e) => loading.Cancel();

    private async void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => await FindAsync(args.QueryText.Trim());

    private async Task FindAsync(string query)
    {
        if (Source.CurrentDid is null) return;
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        found = [];
        ShowFound();
        ErrorBar.IsOpen = false;
        Empty.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Visible;
        try
        {
            var result = await Source.FindFeedsAsync(query, ct);
            if (ct.IsCancellationRequested) return;
            found = result;
            ShowFound();
            Empty.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception) when (ct.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
        }
        Progress.Visibility = Visibility.Collapsed;
    }

    private void ShowPinned()
    {
        Pinned.Children.Clear();
        Pinned.Children.Add(Row(Texts.Following, null, Texts.FollowingInfo, "", null));
        foreach (var feed in App.Store.Settings.Feeds) Pinned.Children.Add(Row(feed.Name, feed.Avatar, "", "", PinButton(feed)));
    }

    private void ShowFound()
    {
        Found.Children.Clear();
        foreach (var info in found)
            Found.Children.Add(Row(info.Feed.Name, info.Feed.Avatar, Texts.FeedBy(info.CreatorHandle), info.Description, PinButton(info.Feed)));
    }

    private Button PinButton(PinnedFeed feed)
    {
        var pinned = App.Store.Settings.Feeds.Any(f => f.Uri == feed.Uri);
        var button = new Button { Content = pinned ? Texts.Unpin : Texts.Pin, VerticalAlignment = VerticalAlignment.Top };
        AutomationProperties.SetName(button, pinned ? Texts.UnpinFeed(feed.Name) : Texts.PinFeed(feed.Name));
        button.Click += (_, _) =>
        {
            var others = App.Store.Settings.Feeds.Where(f => f.Uri != feed.Uri);
            App.Store.SaveSettings(App.Store.Settings with { Feeds = pinned ? [.. others] : [.. others, feed] });
            ShowPinned();
            ShowFound();
        };
        return button;
    }

    private static Grid Row(string name, Uri? avatar, string subtitle, string description, Button? button)
    {
        var secondary = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap };
        title.ShowText(name);
        texts.Children.Add(title);
        if (subtitle.Length > 0)
            texts.Children.Add(new TextBlock { Text = subtitle, Foreground = secondary, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
        if (description.Length > 0)
        {
            var details = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis };
            details.ShowText(description);
            texts.Children.Add(details);
        }

        var picture = new Border
        {
            Width = 40, Height = 40, CornerRadius = new(8), VerticalAlignment = VerticalAlignment.Top,
            Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"],
            Child = avatar is null
                ? new FontIcon { Glyph = "\uE8FD", FontSize = 18 }
                : new Image { Source = new BitmapImage(avatar) { DecodePixelWidth = 80 }, Stretch = Stretch.UniformToFill },
        };

        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        Grid.SetColumn(texts, 1);
        row.Children.Add(picture);
        row.Children.Add(texts);
        if (button is not null) { Grid.SetColumn(button, 2); row.Children.Add(button); }
        return row;
    }
}
