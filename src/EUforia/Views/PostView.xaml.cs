using System.Globalization;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

public sealed partial class PostView : UserControl
{
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    public static readonly DependencyProperty PostProperty = DependencyProperty.Register(
        nameof(Post), typeof(object), typeof(PostView), new(null, (d, e) => ((PostView)d).Show(e.NewValue as Post)));

    public PostView() => InitializeComponent();

    // "object", weil der XAML-Compiler Typen mit required-Eigenschaften nicht erzeugen kann.
    public object? Post
    {
        get => GetValue(PostProperty);
        set => SetValue(PostProperty, value);
    }

    // Die Liste verwendet diese Ansicht für andere Beiträge wieder, deshalb wird immer alles gesetzt.
    private void Show(Post? post)
    {
        if (post is null) return;

        Avatar.DisplayName = post.AuthorName;
        Avatar.ProfilePicture = post.Avatar is null ? null : new BitmapImage(post.Avatar) { DecodePixelWidth = 88 };
        AuthorName.Text = post.AuthorName;
        Handle.Text = "@" + post.AuthorHandle;
        Time.Content = Ago(post.CreatedAt);
        ToolTipService.SetToolTip(Time, post.CreatedAt.ToLocalTime().ToString("f", German) + " – im Browser öffnen");
        SetText(Context, string.Join(" · ", new[]
        {
            post.RepostedBy is null ? null : $"Geteilt von {post.RepostedBy}",
            post.ReplyTo is null ? null : $"Antwort an {post.ReplyTo}",
        }.OfType<string>()));

        Body.Blocks.Clear();
        Body.Visibility = post.Text.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var paragraph = new Paragraph();
        foreach (var segment in post.Text)
        {
            var run = new Run { Text = segment.Text };
            if (segment.Link is not { } link) { paragraph.Inlines.Add(run); continue; }
            var hyperlink = new Hyperlink();
            hyperlink.Inlines.Add(run);
            hyperlink.Click += async (_, _) => await App.OpenAsync(link);
            ToolTipService.SetToolTip(hyperlink, link.ToString());
            paragraph.Inlines.Add(hyperlink);
        }
        Body.Blocks.Add(paragraph);

        ShowImages(post);

        Card.Visibility = post.Card is null ? Visibility.Collapsed : Visibility.Visible;
        CardTitle.Text = post.Card?.Title ?? "";
        SetText(CardDescription, post.Card?.Description ?? "");
        CardHost.Text = post.Card?.Uri.Host ?? "";

        Quote.Visibility = post.Quote is null ? Visibility.Collapsed : Visibility.Visible;
        QuoteAuthor.Text = post.Quote is { } quote ? $"{quote.AuthorName} @{quote.AuthorHandle}" : "";
        SetText(QuoteText, post.Quote?.Text ?? "");
    }

    private void ShowImages(Post post)
    {
        Images.Children.Clear();
        Images.RowDefinitions.Clear();
        Images.ColumnDefinitions.Clear();
        var images = post.HasSensitiveMedia ? [] : post.Images;
        Images.Visibility = images.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        SetText(MediaNote, post.HasSensitiveMedia ? "Sensible Medien ausgeblendet"
            : post.HasVideo ? "Video: zum Abspielen im Browser öffnen" : "");

        var columns = images.Count == 1 ? 1 : 2;
        for (var i = 0; i < columns; i++) Images.ColumnDefinitions.Add(new());
        for (var i = 0; i < images.Count; i++)
        {
            if (i % columns == 0) Images.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var image = images[i];
            var button = new Button
            {
                Padding = new(0),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = new Image
                {
                    Source = new BitmapImage(image.Thumb),
                    Stretch = columns == 1 ? Stretch.Uniform : Stretch.UniformToFill,
                    // Feste Höhe, damit die Liste beim Laden der Bilder nicht springt.
                    Height = columns == 1 ? 320 : 160,
                },
            };
            AutomationProperties.SetName(button, image.Alt.Length > 0 ? image.Alt : "Bild ohne Beschreibung");
            if (image.Alt.Length > 0)
                ToolTipService.SetToolTip(button, new ToolTip { Content = new TextBlock { Text = image.Alt, TextWrapping = TextWrapping.Wrap } });
            button.Click += async (_, _) => await App.OpenAsync(image.Fullsize);
            Grid.SetColumn(button, i % columns);
            Grid.SetRow(button, i / columns);
            Images.Children.Add(button);
        }
    }

    private static void SetText(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static string Ago(DateTimeOffset time) => (DateTimeOffset.Now - time) switch
    {
        { TotalMinutes: < 1 } => "jetzt",
        { TotalHours: < 1 } span => $"{(int)span.TotalMinutes} Min.",
        { TotalDays: < 1 } span => $"{(int)span.TotalHours} Std.",
        _ => time.ToLocalTime().ToString("d", German),
    };

    private async void OnOpenPost(object sender, RoutedEventArgs e) { if (Post is Post post) await App.OpenAsync(post.WebUri); }

    private async void OnOpenCard(object sender, RoutedEventArgs e) { if ((Post as Post)?.Card is { } card) await App.OpenAsync(card.Uri); }

    private async void OnOpenQuote(object sender, RoutedEventArgs e) { if ((Post as Post)?.Quote is { } quote) await App.OpenAsync(quote.WebUri); }
}
