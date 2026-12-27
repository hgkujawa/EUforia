using EUforia.Core;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Alle Chats, zuletzt aktive zuerst, und die Anfragen von Personen, denen man nicht folgt.</summary>
public sealed partial class ChatsView : Page
{
    private CancellationTokenSource loading = new();
    private string? cursor;
    private bool requests;

    public ChatsView()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        EndlessScroll.Attach(Scroller, MoreButton, async () => await LoadAsync(loading.Token), () => ErrorBar.IsOpen);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await ReloadAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => loading.Cancel();

    private async void OnFilter(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        var showRequests = sender.SelectedItem == RequestsItem;
        if (showRequests == requests) return;
        requests = showRequests;
        await ReloadAsync();
    }

    /// <summary>Lädt neu, etwa wenn das Fenster aus dem Infobereich zurückkommt.</summary>
    public async void Refresh() => await ReloadAsync();

    private async Task ReloadAsync()
    {
        loading.Cancel();
        loading = new();
        Items.Children.Clear();
        cursor = null;
        if (App.Account.Session is null && !Source.Demo)
        {
            ShowNote(Texts.SignInForChats);
            return;
        }
        await LoadAsync(loading.Token);
    }

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync(loading.Token);

    private async Task LoadAsync(CancellationToken ct)
    {
        Progress.Visibility = Visibility.Visible;
        MoreButton.Visibility = Visibility.Collapsed;
        ErrorBar.IsOpen = false;
        Note.Visibility = Visibility.Collapsed;
        try
        {
            var page = await ChatSource.ConversationsAsync(requests, cursor, ct);
            if (ct.IsCancellationRequested) return;
            foreach (var convo in page.Items) Items.Children.Add(Row(convo));
            cursor = page.Cursor;
            MoreButton.Visibility = cursor is null ? Visibility.Collapsed : Visibility.Visible;
            if (Items.Children.Count == 0) ShowNote(requests ? Texts.NoChatRequests : Texts.NoChats);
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

    private static Button Row(Conversation convo)
    {
        var own = Source.CurrentDid;
        var others = convo.Others(own);
        var line = new Grid { ColumnSpacing = 12, Padding = new(16, 12, 16, 12) };
        line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new());
        line.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        line.Children.Add(Picture(others[0], 44));

        var unread = convo.Unread > 0;
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        Grid.SetColumn(text, 1);
        text.Children.Add(new TextBlock
        {
            Text = convo.Title(own), FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
        });
        if (convo.Last is { } last)
        {
            var preview = last.Deleted ? Texts.MessageDeleted : last.Text;
            if (last.SenderDid == own) preview = $"{Texts.You}: {preview}";
            var line2 = new TextBlock
            {
                Text = preview, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap,
                FontWeight = unread ? FontWeights.SemiBold : FontWeights.Normal,
            };
            // Gelesenes etwas blasser, Ungelesenes in normaler Farbe.
            if (!unread) line2.Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
            text.Children.Add(line2);
        }
        line.Children.Add(text);

        var side = new StackPanel { Spacing = 4, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right };
        Grid.SetColumn(side, 2);
        if (convo.Last is { } at)
            side.Children.Add(new TextBlock
            {
                Text = PostView.Ago(at.SentAt), HorizontalAlignment = HorizontalAlignment.Right,
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
        if (convo.Muted) side.Children.Add(new FontIcon { Glyph = "\uE74F", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Right });
        else if (unread) side.Children.Add(new InfoBadge { Value = convo.Unread, HorizontalAlignment = HorizontalAlignment.Right });
        line.Children.Add(side);

        var button = new Button
        {
            Content = line, Padding = new(0), BorderThickness = new(0, 0, 0, 1), CornerRadius = new(0), Background = new SolidColorBrush(Colors.Transparent),
            BorderBrush = (Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
            HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, convo.Title(own) + (unread ? $", {Texts.UnreadChats(convo.Unread)}" : ""));
        button.Click += (_, _) => App.ShowChat(convo.Id);
        return button;
    }

    internal static PersonPicture Picture(Profile person, double size) => new()
    {
        Width = size, Height = size, DisplayName = person.Name,
        ProfilePicture = person.Avatar is null ? null : new BitmapImage(person.Avatar) { DecodePixelWidth = (int)(size * 2) },
    };
}
