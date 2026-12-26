using EUforia.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Rechte Spalte: beliebte Hashtags und aktivste Konten aus der eigenen Timeline der letzten 24 Stunden.</summary>
public sealed partial class TrendsPanel : UserControl
{
    // So viele Seiten der Timeline zu je 50 Beiträgen höchstens, alle zehn Minuten neu.
    private const int MaxPages = 10;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly StackPanel panel = new() { Spacing = 16 };
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer timer;
    private CancellationTokenSource loading = new();
    private List<Post> posts = [];

    public TrendsPanel()
    {
        Content = panel;
        Visibility = Visibility.Collapsed;
        timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = Interval;
        timer.Tick += async (_, _) => await LoadAsync();
        Loaded += async (_, _) =>
        {
            timer.Start();
            await LoadAsync();
        };
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(async () => await LoadAsync());
        // Andere Sprachen oder neue Stummschaltungen: neu zählen, ohne neu zu laden.
        App.Store.SettingsChanged += () => DispatcherQueue.TryEnqueue(async () =>
        {
            if (Wanted && !on) await LoadAsync();
            else Show();
        });
    }

    private bool on;

    private static bool Wanted => App.Store.Settings.ShowTags || App.Store.Settings.ShowActiveAccounts;

    private async Task LoadAsync()
    {
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        on = Wanted;
        if (!on || App.Account.Session is null && !Source.Demo)
        {
            posts = [];
            Show();
            return;
        }
        try
        {
            // Die Startseite hat Vorrang.
            if (posts.Count == 0) await Task.Delay(1500, ct);
            var collected = new List<Post>();
            string? cursor = null;
            for (var page = 0; page < MaxPages; page++)
            {
                var result = await Source.TimelineAsync(cursor, ct);
                collected.AddRange(result.Posts);
                // Genug, sobald die Timeline über die 24 Stunden hinaus reicht. Geteilte Beiträge sagen darüber nichts, sie können Jahre alt sein.
                if (result.Cursor is null || result.Cursor == cursor || result.Posts.Count == 0
                    || result.Posts.LastOrDefault(p => p.RepostedBy is null)?.CreatedAt < DateTimeOffset.Now - Trends.Window) break;
                cursor = result.Cursor;
            }
            if (ct.IsCancellationRequested) return;
            posts = collected;
            Show();
        }
        catch { }
    }

    private void Show()
    {
        panel.Children.Clear();
        var trends = Trends.From(posts, App.Store.Settings, Source.CurrentDid, DateTimeOffset.Now);
        var (showTags, showAccounts) = (App.Store.Settings.ShowTags && trends.Tags.Count > 0, App.Store.Settings.ShowActiveAccounts && trends.Accounts.Count > 0);
        Visibility = showTags || showAccounts ? Visibility.Visible : Visibility.Collapsed;
        if (Visibility == Visibility.Collapsed) return;

        if (showTags)
        {
            var tags = AddSection(Texts.PopularTags);
            foreach (var tag in trends.Tags)
                tags.Children.Add(Row(null, "#" + tag.Tag, Texts.PostsCount(tag.Posts), () => App.ShowSearch("#" + tag.Tag)));
        }
        if (showAccounts)
        {
            var accounts = AddSection(Texts.ActiveAccounts, App.Store.Settings.ActiveAccountsOpen,
                open => App.Store.SaveSettings(App.Store.Settings with { ActiveAccountsOpen = open }));
            foreach (var account in trends.Accounts)
            {
                var picture = new PersonPicture
                {
                    Width = 32, Height = 32, DisplayName = account.Name,
                    ProfilePicture = account.Avatar is null ? null : new BitmapImage(account.Avatar) { DecodePixelWidth = 64 },
                };
                accounts.Children.Add(Row(picture, account.Name, Texts.PostsCount(account.Posts), () => App.ShowProfile(account.Did)));
            }
        }
        panel.Children.Add(new TextBlock
        {
            Text = Texts.TrendsNote, TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
    }

    private StackPanel AddSection(string title, bool? open = null, Action<bool>? toggled = null)
    {
        var (card, list) = Section(title, open, toggled);
        panel.Children.Add(card);
        return list;
    }

    internal static (Border Card, StackPanel List) Section(string title, bool? open = null, Action<bool>? toggled = null)
    {
        var list = new StackPanel { Visibility = open == false ? Visibility.Collapsed : Visibility.Visible };
        FrameworkElement heading = new TextBlock { Text = title, Margin = new(16, 0, 16, 4), Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] };
        // Mit open lässt sich der Abschnitt über seine Überschrift auf- und zuklappen.
        if (open is { } isOpen)
        {
            heading.Margin = new(0);
            var arrow = new FontIcon { Glyph = isOpen ? "\uE70E" : "\uE70D", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right };
            var button = new Button
            {
                Content = new Grid { Children = { heading, arrow } }, Padding = new(16, 4, 16, 4), BorderThickness = new(0), CornerRadius = new(0),
                Background = new SolidColorBrush(Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
                // Sonst spränge der Fokus nach dem Klick ins Suchfeld.
                AllowFocusOnInteraction = false,
            };
            AutomationProperties.SetName(button, $"{title}: {(isOpen ? Texts.Collapse : Texts.Expand)}");
            button.Click += (_, _) => toggled?.Invoke(!isOpen);
            heading = button;
        }
        var card = new Border
        {
            CornerRadius = new(8), Padding = new(0, 12, 0, 8), BorderThickness = new(1),
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    heading,
                    list,
                },
            },
        };
        AutomationProperties.SetName(list, title);
        return (card, list);
    }

    internal static Button Row(FrameworkElement? picture, string title, string detail, Action open, int lines = 1)
    {
        var line = new Grid { ColumnSpacing = picture is null ? 0 : 12 };
        line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new());
        if (picture is not null) line.Children.Add(picture);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap, MaxLines = lines });
        text.Children.Add(new TextBlock
        {
            Text = detail, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        line.Children.Add(text);
        var button = new Button
        {
            Content = line, Padding = new(16, 6, 16, 6), BorderThickness = new(0), CornerRadius = new(0), Background = new SolidColorBrush(Colors.Transparent),
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, $"{title}, {detail}");
        button.Click += (_, _) => open();
        return button;
    }
}
