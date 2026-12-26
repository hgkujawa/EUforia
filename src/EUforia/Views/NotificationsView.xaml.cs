using EUforia.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Benachrichtigungen: alle oder nur Antworten, Erwähnungen und Zitate.</summary>
public sealed partial class NotificationsView : Page
{
    private CancellationTokenSource loading = new();
    private string? cursor;
    private bool mentionsOnly;

    public NotificationsView()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        EndlessScroll.Attach(Scroller, MoreButton, async () => await LoadAsync(loading.Token, first: false), () => ErrorBar.IsOpen);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await ReloadAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => loading.Cancel();

    private async void OnFilter(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        var mentions = sender.SelectedItem != AllItem;
        if (mentions == mentionsOnly) return;
        mentionsOnly = mentions;
        await ReloadAsync();
    }

    /// <summary>Lädt neu, wenn inzwischen etwas dazugekommen ist.</summary>
    public async void Refresh() => await ReloadAsync();

    private async Task ReloadAsync()
    {
        loading.Cancel();
        loading = new();
        Items.Children.Clear();
        cursor = null;
        if (App.Account.Session is null && !Source.Demo)
        {
            ShowNote(Texts.SignInForNotifications);
            return;
        }
        await LoadAsync(loading.Token, first: true);
    }

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync(loading.Token, first: false);

    private async Task LoadAsync(CancellationToken ct, bool first)
    {
        Progress.Visibility = Visibility.Visible;
        MoreButton.Visibility = Visibility.Collapsed;
        ErrorBar.IsOpen = false;
        Note.Visibility = Visibility.Collapsed;
        try
        {
            var page = await Source.NotificationsAsync(cursor, mentionsOnly, ct);
            var posts = (await Source.PostsAsync(NotificationParser.PostsToLoad(page.Items), ct)).ToDictionary(p => p.AtUri);
            if (ct.IsCancellationRequested) return;
            foreach (var item in page.Items)
                if (Row(item, posts) is { } row) Items.Children.Add(row);
            cursor = page.Cursor;
            MoreButton.Visibility = cursor is null ? Visibility.Collapsed : Visibility.Visible;
            if (Items.Children.Count == 0) ShowNote(Texts.NoNotifications);
            // Wer die Seite gesehen hat, hat die neuen Benachrichtigungen gesehen.
            if (first && !mentionsOnly)
            {
                await Source.UpdateSeenAsync();
                App.SetUnread(0);
            }
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
            if (Items.Children.Count > 0) MoreButton.Visibility = Visibility.Visible;
        }
        Progress.Visibility = Visibility.Collapsed;
    }

    private void ShowNote(string text)
    {
        Note.Text = text;
        Note.Visibility = Visibility.Visible;
    }

    private static UIElement? Row(Notification item, IReadOnlyDictionary<string, Post> posts)
    {
        var post = item.PostUri is { } uri && posts.TryGetValue(uri, out var found) ? found : null;
        if (item.ShowsPost && post is null) return null;

        var line = new Grid { ColumnSpacing = 12, Padding = new(16, 12, 16, post is null ? 12 : 0) };
        line.ColumnDefinitions.Add(new() { Width = new(36) });
        line.ColumnDefinitions.Add(new());
        line.Children.Add(Icon(item.Reason));

        var content = new StackPanel { Spacing = 6 };
        Grid.SetColumn(content, 1);
        line.Children.Add(content);
        if (post is null) content.Children.Add(Avatars(item));

        var text = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var names = new Run { FontWeight = FontWeights.SemiBold };
        names.Text = Texts.Who([.. item.Authors.Select(a => a.Name)]);
        text.Inlines.Add(names);
        text.Inlines.Add(new Run { Text = $" {Texts.NotificationText(item.Reason, item.Authors.Count > 1)}" });
        text.Inlines.Add(new Run { Text = $" · {PostView.Ago(item.At)}", Foreground = Secondary });
        content.Children.Add(text);

        if (item.SubjectUri is { } subject && posts.TryGetValue(subject, out var own) && string.Concat(own.Text.Select(s => s.Text)) is { Length: > 0 } snippet)
            content.Children.Add(new TextBlock { Text = snippet, Foreground = Secondary, TextWrapping = TextWrapping.Wrap, MaxLines = 3, TextTrimming = TextTrimming.CharacterEllipsis });

        var panel = new StackPanel { Background = item.IsRead ? null : (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"] };
        if (post is null)
        {
            // Ganze Zeile anklickbar: der Beitrag, oder bei Followern das Profil.
            var button = new Button
            {
                Content = line, Padding = new(0), BorderThickness = new(0), CornerRadius = new(0), Background = new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, $"{names.Text} {Texts.NotificationText(item.Reason, item.Authors.Count > 1)}");
            button.Click += (_, _) =>
            {
                if (item.SubjectUri is { } target && target.Contains("/app.bsky.feed.post/")) App.ShowThread(target);
                else App.ShowProfile(item.Authors[0].Did);
            };
            panel.Children.Add(button);
        }
        else
        {
            panel.Children.Add(line);
            App.Actions.Refresh(post);
            panel.Children.Add(new PostView { Post = post });
        }
        return new Border
        {
            Child = panel,
            BorderBrush = (Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
            BorderThickness = new(0, 0, 0, post is null ? 1 : 0),
        };
    }

    private static Brush Secondary => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];

    private static FrameworkElement Icon(string reason)
    {
        var (glyph, color) = reason switch
        {
            "like" or "like-via-repost" => ("\uEB52", Windows.UI.Color.FromArgb(255, 0xE0, 0x24, 0x5E)),
            "repost" or "repost-via-repost" => ("\uE8EE", Windows.UI.Color.FromArgb(255, 0x13, 0xA1, 0x0E)),
            "follow" or "starterpack-joined" => ("\uE8FA", (Windows.UI.Color?)null),
            "reply" => ("\uE8BD", null),
            "quote" => ("\uE8F2", null),
            "subscribed-post" => ("\uEA8F", null),
            "verified" or "unverified" => ("\uE73E", null),
            _ => ("\uE910", null),
        };
        return new FontIcon
        {
            Glyph = glyph, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 4, 0, 0),
            Foreground = color is { } c ? new SolidColorBrush(c) : (Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"],
        };
    }

    private const int MaxAvatars = 8;

    /// <summary>Öffnet die Liste aller Personen hinter einer Mitteilung, null, wenn es keine gibt.</summary>
    private static Action? ShowAll(Notification item) => item.Reason switch
    {
        "follow" => App.ShowOwnFollowers,
        "like" or "repost" when item.SubjectUri is { } uri && uri.Contains("/app.bsky.feed.post/") =>
            () => App.ShowReactions(uri, item.Reason == "repost", item.Authors),
        _ => null,
    };

    private static StackPanel Avatars(Notification item)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var author in item.Authors.Take(MaxAvatars))
        {
            var picture = new PersonPicture
            {
                Width = 32, Height = 32, DisplayName = author.Name,
                ProfilePicture = author.Avatar is null ? null : new BitmapImage(author.Avatar) { DecodePixelWidth = 64 },
            };
            // Eigener Knopf in der anklickbaren Zeile: Das Bild führt zum Profil, der Rest zum Beitrag.
            var button = new Button
            {
                Content = picture, Padding = new(0), BorderThickness = new(0), CornerRadius = new(16), Background = new SolidColorBrush(Colors.Transparent),
            };
            AutomationProperties.SetName(button, author.Name);
            button.Click += (_, _) => App.ShowProfile(author.Did);
            ProfileCard.Attach(button, () => author);
            row.Children.Add(button);
        }
        if (item.Authors.Count > MaxAvatars && ShowAll(item) is { } all)
        {
            var more = new Button
            {
                Content = $"+{item.Authors.Count - MaxAvatars}", Height = 32, MinWidth = 32, Padding = new(8, 0, 8, 0), CornerRadius = new(16), FontSize = 12,
            };
            AutomationProperties.SetName(more, Texts.ShowAllPeople);
            ToolTipService.SetToolTip(more, Texts.ShowAllPeople);
            more.Click += (_, _) => all();
            row.Children.Add(more);
        }
        return row;
    }
}
