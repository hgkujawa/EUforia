using System.Globalization;
using EUforia.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

public sealed partial class PostView : UserControl
{
    public static readonly DependencyProperty PostProperty = DependencyProperty.Register(
        nameof(Post), typeof(object), typeof(PostView), new(null, (d, e) => ((PostView)d).Show(e.NewValue as Post)));

    public PostView()
    {
        InitializeComponent();
        // Auch wenn der Text das Ereignis schon für die Auswahl verwendet hat.
        Surface.AddHandler(TappedEvent, new Microsoft.UI.Xaml.Input.TappedEventHandler(OnTapped), handledEventsToo: true);
        ProfileCard.Attach(AvatarButton, () => Post is Post post ? new(post.AuthorDid, post.AuthorName, post.AuthorHandle, post.Avatar) : null);
        Loaded += (_, _) =>
        {
            Watch(Post is Post post ? App.Actions.StateOf(post) : null);
            VideoAutoplay.Add(this);
            MinutePassed -= ShowTime;
            MinutePassed += ShowTime;
            ShowTime();
        };
        Unloaded += (_, _) =>
        {
            VideoAutoplay.Remove(this);
            MinutePassed -= ShowTime;
            Watch(null);
            Player.Stop();
            Video.Stop();
        };
        Video.Stopped += () => { Video.Visibility = Visibility.Collapsed; if (Post is Post shown) ShowImages(shown); };
        Player.Stopped += () => ShowCardMedia(Post as Post);
    }

    // "object", weil der XAML-Compiler Typen mit required-Eigenschaften nicht erzeugen kann.
    public object? Post
    {
        get => GetValue(PostProperty);
        set => SetValue(PostProperty, value);
    }

    private static event Action? MinutePassed;

    /// <summary>Alle sichtbaren Beiträge zeigen ihr Alter neu an.</summary>
    internal static void UpdateTimes() => MinutePassed?.Invoke();

    private void ShowTime()
    {
        if (Post is not Post post) return;
        var text = ((Part ?? (post is { LongPart: { } mark, Continuation.Count: 0 } ? Texts.Part(mark.Index, mark.Count) : null)) is { } part ? part + " · " : "") + Ago(post.CreatedAt) + (post.EditedAt is null ? "" : " · " + Texts.Edited);
        if (Time.Content as string != text) Time.Content = text;
    }

    // Die Liste verwendet diese Ansicht für andere Beiträge wieder, deshalb wird immer alles gesetzt.
    private void Show(Post? post)
    {
        Player.Stop();
        Video.Stop();
        if (post is null) { Watch(null); return; }
        if (IsLoaded) Watch(App.Actions.StateOf(post));

        ShowComments(post);
        Avatar.DisplayName = post.AuthorName;
        Avatar.ProfilePicture = post.Avatar is null ? null : new BitmapImage(post.Avatar) { DecodePixelWidth = 88 };
        AutomationProperties.SetName(AvatarButton, Texts.OpenProfile(post.AuthorName));
        Author.Inlines.Clear();
        Author.Inlines.AddText(post.AuthorName, run => run.FontWeight = FontWeights.SemiBold);
        Author.Inlines.Add(new Run { Text = " @" + post.AuthorHandle, Foreground = Context.Foreground });
        // Teil eines langen Beitrags ("2/5") und ob er bearbeitet wurde.
        ShowTime();
        ToolTipService.SetToolTip(Time, post.CreatedAt.ToLocalTime().ToString("f", Texts.Culture) + " – " + Texts.OpenPost);
        Context.Inlines.Clear();
        if (post.IsPinned) Context.Inlines.Add(new Run { Text = Texts.PinnedPost });
        if (post.RepostedBy is { } reposter) AddContext(Texts.RepostedBy(reposter.Name), reposter.Did);
        if (post.ReplyTo is { } parent) AddContext(Texts.ReplyTo(parent.Name), parent.Did);
        Context.Visibility = Context.Inlines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

        Body.Blocks.Clear();
        var text = post.FullText;
        // In Listen beginnt ein sehr langer Beitrag gekürzt, sonst nähme er mehrere Bildschirme ein.
        var shorten = !Whole && unfolded != post.AtUri && post.Continuation.Count > 0 && text.Sum(t => t.Text.Length) > 900;
        Body.MaxLines = shorten ? 14 : 0;
        Body.TextTrimming = shorten ? TextTrimming.CharacterEllipsis : TextTrimming.None;
        UnfoldButton.Visibility = shorten ? Visibility.Visible : Visibility.Collapsed;
        Body.Visibility = text.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var paragraph = new Paragraph();
        // Nur Emojis: größer. Die Ansicht wird wiederverwendet, deshalb sonst zurück auf die übliche Größe.
        if (text.All(t => t.Link is null) && Emojis.FontSize(string.Concat(text.Select(t => t.Text))) is { } size) paragraph.FontSize = size;
        RichText.Fill(paragraph.Inlines, text, MarkLinkClicked);
        RichText.UnderlineOnHover(Body);
        Body.Blocks.Add(paragraph);

        ShowImages(post);

        Card.Visibility = post.Card is null ? Visibility.Collapsed : Visibility.Visible;
        CardTitle.ShowText(post.Card?.Title ?? "");
        SetText(CardDescription, post.Card?.Description ?? "");
        CardHost.Text = post.Card is { IsMini: true } ? Texts.MiniNote : post.Card?.Uri.Host ?? "";

        ShowCardMedia(post);

        Quote.Visibility = post.Quote is null ? Visibility.Collapsed : Visibility.Visible;
        QuoteAuthor.ShowText(post.Quote is { } quote ? $"{quote.AuthorName} @{quote.AuthorHandle}" : "");
        SetText(QuoteText, post.Quote?.Text ?? "");
        ShowQuoteMedia(post.Quote);
    }

    // Im Zitat sind Bilder und Videos nur Vorschau: Ein Klick öffnet den zitierten Beitrag, dort lassen sie sich vergrößern und abspielen.
    private void ShowQuoteMedia(QuotedPost? quote)
    {
        QuoteMedia.Children.Clear();
        QuoteAvatar.DisplayName = quote?.AuthorName ?? "";
        QuoteAvatar.ProfilePicture = quote?.Avatar is { } avatar ? new BitmapImage(avatar) { DecodePixelWidth = 40 } : null;
        var covered = quote is { Labels.Count: > 0 } && App.Store.Settings.Content.ModeFor(quote.Labels) != LabelMode.Show;
        var images = quote is null || covered ? [] : quote.Images;
        var card = quote?.Card;
        SetText(QuoteNote, covered ? Texts.SensitiveMedia : card is not null ? $"{card.Title}\n{card.Uri.Host}" : "");
        if (!covered && images.Count == 0 && card?.Thumb is { } thumb) images = [new(thumb, card.Uri, card.Title) { Ratio = 1.91 }];
        var blank = !covered && quote is { HasVideo: true } && images.Count == 0;
        QuoteMedia.Visibility = images.Count == 0 && !blank ? Visibility.Collapsed : Visibility.Visible;

        var gallery = images.Count > 1 ? new GalleryPanel { Target = 0.4 } : null;
        if (gallery is not null) QuoteMedia.Children.Add(gallery);
        for (var i = 0; i < Math.Max(images.Count, blank ? 1 : 0); i++)
        {
            var image = blank ? null : images[i];
            var content = new Grid { CornerRadius = new(8), Background = (Brush)Application.Current.Resources["ControlFillColorSecondaryBrush"] };
            var source = image is null ? null : new BitmapImage(image.Thumb);
            if (source is not null)
            {
                var picture = new Image { Source = source, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(picture, image!.Alt.Length > 0 ? image.Alt : Texts.ImageWithoutDescription);
                content.Children.Add(picture);
            }
            if (quote!.HasVideo) content.Children.Add(PlayBadge());
            if (gallery is null)
            {
                var panel = new AspectPanel { Ratio = image?.Ratio ?? (quote.HasVideo ? 16.0 / 9 : 1), HorizontalAlignment = HorizontalAlignment.Left, Children = { content } };
                if (source is not null && image!.Ratio is null) source.ImageOpened += (_, _) => panel.Ratio = (double)source.PixelWidth / source.PixelHeight;
                QuoteMedia.Children.Add(panel);
            }
            else
            {
                var index = i;
                gallery.Add(content, image!.Ratio ?? 1);
                if (image.Ratio is null) source!.ImageOpened += (_, _) => gallery.SetRatio(index, (double)source.PixelWidth / source.PixelHeight);
            }
        }
    }

    private static Border PlayBadge() => new()
    {
        Width = 56, Height = 56, CornerRadius = new(28), Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xB0, 0, 0, 0)),
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        Child = new FontIcon { Glyph = "\uF5B0", FontSize = 24, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White) },
    };

    private void ShowCardMedia(Post? post)
    {
        var card = post is not null && !Covered(post) ? post.Card : null;
        var player = card?.Player is { } found && App.Store.Settings.CanPlay(found.Service) ? found : null;
        CardMedia.Visibility = card?.Thumb is null && player is null ? Visibility.Collapsed : Visibility.Visible;
        // Das übliche Format der Vorschaubilder, bei Videos schon das des Players.
        CardMedia.Ratio = player is { Height: null } ? 16.0 / 9 : card?.Thumb is null ? 4 : 1.91;
        CardThumb.Source = card?.Thumb is { } thumb ? new BitmapImage(thumb) : null;
        PlayIcon.Visibility = player is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(CardMediaButton, player is null ? Texts.OpenInBrowserMenu : Texts.Play(player.Service.Name));
    }

    private async void OnCardMedia(object sender, RoutedEventArgs e)
    {
        if ((Post as Post)?.Card is not { } card) return;
        if (card.Player is not { } player || !App.Store.Settings.CanPlay(player.Service)) { await App.OpenAsync(card.Uri); return; }
        CardMedia.Visibility = Visibility.Collapsed;
        try { await Player.PlayAsync(player); }
        catch (Exception ex) { App.ShowError(ex); }
    }

    private void AddContext(string text, string did)
    {
        if (Context.Inlines.Count > 0) Context.Inlines.Add(new Run { Text = " · " });
        var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None, Foreground = Context.Foreground };
        link.Inlines.AddText(text);
        link.Click += (_, _) =>
        {
            MarkLinkClicked();
            App.ShowProfile(did);
        };
        Context.Inlines.Add(link);
    }

    private void ShowImages(Post post)
    {
        Images.Children.Clear();
        videoRatio = null;
        var covered = Covered(post);
        var images = covered ? [] : post.Images;
        // Ein Video ohne Vorschaubild bekommt trotzdem eine Fläche zum Abspielen.
        var blank = !covered && post.HasVideo && images.Count == 0;
        Images.Visibility = images.Count == 0 && !blank ? Visibility.Collapsed : Visibility.Visible;
        SetText(MediaNote, covered ? Texts.SensitiveMedia
            : post.HasVideo && post.VideoStream is null ? Texts.VideoInBrowser : "");
        RevealButton.Content = Texts.ShowMedia;
        RevealButton.Visibility = covered ? Visibility.Visible : Visibility.Collapsed;

        if (!covered && post.HasVideo)
        {
            Images.Children.Add(VideoTile(post, images.Count > 0 ? images[0] : null));
            return;
        }

        var gallery = images.Count > 1 ? new GalleryPanel() : null;
        if (gallery is not null) Images.Children.Add(gallery);
        for (var i = 0; i < images.Count; i++)
        {
            var image = images[i];
            var source = new BitmapImage(image.Thumb);
            var button = new Button
            {
                Padding = new(0),
                CornerRadius = new(8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                // Wird doch etwas abgeschnitten, dann an beiden Rändern gleich viel.
                Content = new Image { Source = source, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            AutomationProperties.SetName(button, image.Alt.Length > 0 ? image.Alt : Texts.ImageWithoutDescription);
            if (image.Alt.Length > 0)
                ToolTipService.SetToolTip(button, new ToolTip { Content = new TextBlock { Text = image.Alt, TextWrapping = TextWrapping.Wrap } });
            var index = i;
            button.Click += (_, _) => App.ShowImages(images, index);
            // Die Größe steht vor dem Laden fest, damit die Liste nicht springt.
            if (gallery is null)
            {
                var panel = new AspectPanel { Ratio = image.Ratio ?? 1, HorizontalAlignment = HorizontalAlignment.Left, Children = { button } };
                if (image.Ratio is null) source.ImageOpened += (_, _) => panel.Ratio = (double)source.PixelWidth / source.PixelHeight;
                Images.Children.Add(panel);
            }
            else
            {
                gallery.Add(button, image.Ratio ?? 1);
                if (image.Ratio is null) source.ImageOpened += (_, _) => gallery.SetRatio(index, (double)source.PixelWidth / source.PixelHeight);
            }
        }
    }

    // Das Standbild mit Abspielknopf; geladen wird das Video erst nach dem Klick.
    private AspectPanel VideoTile(Post post, PostImage? still)
    {
        var ratio = still?.Ratio ?? 16.0 / 9;
        var content = new Grid();
        if (still is not null) content.Children.Add(new Image { Source = new BitmapImage(still.Thumb), Stretch = Stretch.UniformToFill });
        content.Children.Add(PlayBadge());
        var button = new Button
        {
            Padding = new(0), CornerRadius = new(8), Content = content,
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
        };
        var alt = still is { Alt: { Length: > 0 } text } && text != "Video" ? text : null;
        AutomationProperties.SetName(button, alt is null ? Texts.PlayVideo : $"{Texts.PlayVideo}: {alt}");
        if (alt is not null) ToolTipService.SetToolTip(button, new ToolTip { Content = new TextBlock { Text = alt, TextWrapping = TextWrapping.Wrap } });
        button.Click += async (_, _) =>
        {
            if (post.VideoStream is null) await App.OpenAsync(post.WebUri);
            else PlayVideo(byItself: false);
        };
        videoRatio = post.VideoStream is null ? null : ratio;
        return new AspectPanel { Ratio = ratio, HorizontalAlignment = HorizontalAlignment.Left, Children = { button } };
    }

    // Seitenverhältnis des Standbilds, solange ein abspielbares Video zu sehen ist.
    private double? videoRatio;
    private string? failedVideo;

    /// <summary>Der eigentliche Beitrag in der Unterhaltung: sein Video startet, sobald es zu sehen ist. Vor Post setzen.</summary>
    internal bool IsMainPost { get; init; }

    internal bool HasVideoArea => videoRatio is not null || Video.IsPlayingVideo;

    internal bool IsPlayingVideo => Video.IsPlayingVideo;

    internal bool StartedItself => Video.StartedItself;

    internal bool CanAutoplay => videoRatio is not null && Post is Post post && failedVideo != post.AtUri;

    internal void StopVideo() => Video.Stop();

    /// <summary>Welcher Anteil des Videos im Fenster zu sehen ist, und wo seine Mitte liegt (0 oben, 1 unten).</summary>
    internal (double Share, double Center) VideoPosition()
    {
        FrameworkElement area = Video.IsPlayingVideo ? Video : Images;
        if (XamlRoot is not { Size.Height: > 0 } root || area.ActualHeight <= 0) return (0, 0);
        // Auch die Liste eines anderen Feeds ist geladen, nur nicht sichtbar.
        for (DependencyObject? element = area; element is not null; element = VisualTreeHelper.GetParent(element))
            if (element is UIElement { Visibility: Visibility.Collapsed }) return (0, 0);
        var top = area.TransformToVisual(null).TransformPoint(new()).Y;
        var visible = Math.Min(top + area.ActualHeight, root.Size.Height) - Math.Max(top, 0);
        return (Math.Max(0, visible / area.ActualHeight), (top + area.ActualHeight / 2) / root.Size.Height);
    }

    internal void PlayVideo(bool byItself)
    {
        if (Post is not Post { VideoStream: { } stream } post || videoRatio is not { } ratio) return;
        Images.Visibility = Visibility.Collapsed;
        Video.Visibility = Visibility.Visible;
        Video.PlayVideo(stream, ratio, post.Images.Count > 0 ? post.Images[0].Thumb : null, byItself, () =>
        {
            // Von selbst nicht noch einmal versuchen, und auch nichts melden: niemand hat es verlangt.
            failedVideo = post.AtUri;
            if (!byItself) App.ShowNotice(Texts.VideoPlayFailed, Texts.OpenInBrowserMenu, async () => await App.OpenAsync(post.WebUri));
        });
    }

    private static void SetText(TextBlock block, string text)
    {
        block.ShowText(text);
        block.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    internal static string Ago(DateTimeOffset time) => Texts.Age(time, DateTimeOffset.Now, App.Store.Settings.ShowDates);

    private void OnOpenAuthor(object sender, RoutedEventArgs e) => OpenAuthor();

    private void OnOpenAuthorLink(Hyperlink sender, HyperlinkClickEventArgs e)
    {
        MarkLinkClicked();
        OpenAuthor();
    }

    private void OpenAuthor() { if (Post is Post post) App.ShowProfile(post.AuthorDid); }

    private static long linkClickedAt;

    private static bool LinkClickedRecently => Environment.TickCount64 - linkClickedAt < 500;

    /// <summary>Öffnet den Beitrag, wenn der Klick nicht einem Link im Text galt. Der Link meldet sich erst danach.</summary>
    public static void OpenUnlessLink(Microsoft.UI.Dispatching.DispatcherQueue queue, Post post) =>
        queue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (!LinkClickedRecently) App.ShowThread(post.AtUri); });

    private static void MarkLinkClicked() => linkClickedAt = Environment.TickCount64;

    // Klick irgendwo auf den Beitrag öffnet die Unterhaltung, außer auf Knöpfe und Links, die etwas Eigenes tun.
    private void OnTapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        for (var element = e.OriginalSource as DependencyObject; element is not null && element != this; element = VisualTreeHelper.GetParent(element))
            if (element is Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or TextBox or PlayerHost or PostView) return;
        if (Post is not Post post) return;
        // Ein Kommentar unter dem Beitrag öffnet sich selbst, nicht den Beitrag darüber.
        if (nested && !LinkClickedRecently)
        {
            App.ShowThread(post.AtUri);
            MarkLinkClicked();
        }
        else if (!nested) OpenUnlessLink(DispatcherQueue, post);
    }

    // Wer bei einem Beitrag "Pokaż" geklickt hat, sieht dessen Bilder, bis die Ansicht einen anderen zeigt.
    private string? revealed;

    // Bilder hinter einem Hinweis: bei "Ostrzegaj", und in der Einzelansicht auch bei "Ukryj".
    private bool Covered(Post post) => post.HasSensitiveMedia && revealed != post.AtUri
        && App.Store.Settings.Content.ModeFor(post.Labels) != LabelMode.Show;

    private void OnReveal(object sender, RoutedEventArgs e)
    {
        if (Post is not Post post) return;
        revealed = post.AtUri;
        ShowImages(post);
        ShowCardMedia(post);
    }

    private string? unfolded;

    /// <summary>Lange Beiträge ganz zeigen, etwa in der Unterhaltung. Vor Post setzen.</summary>
    internal bool Whole { get; set; }

    private void OnUnfold(object sender, RoutedEventArgs e)
    {
        unfolded = (Post as Post)?.AtUri;
        Body.MaxLines = 0;
        UnfoldButton.Visibility = Visibility.Collapsed;
    }

    private bool nested;
    private bool lineBelow;

    /// <summary>Linie unter dem Profilbild nach unten, zu den Antworten darunter. Vor Post setzen.</summary>
    internal bool LineBelow { get => lineBelow; set => lineBelow = value; }

    /// <summary>Position in einem langen Beitrag, etwa "2/5"; vor dem Setzen von Post festlegen.</summary>
    internal string? Part { get; set; }

    /// <summary>Ohne Trennlinie unten, wenn die Umgebung selbst trennt. Vor Post setzen.</summary>
    internal bool NoDivider { get; set; }

    // Wie im Thread: die letzten Kommentare darunter, mit einer Linie zwischen den Bildern.
    private void ShowComments(Post post)
    {
        CommentsPanel.Children.Clear();
        ThreadLine.Visibility = post.Comments.Count > 0 || lineBelow ? Visibility.Visible : Visibility.Collapsed;
        // Keine Trennlinie zwischen einem Kommentar und seinen Antworten, die Linie verbindet sie.
        if (lineBelow || NoDivider) Surface.BorderThickness = new(0);
        ThreadLine.Margin = new(0, 50, 0, -12);
        if (post.Comments.Count == 0) return;
        if (post.Replies > post.Comments.Count)
        {
            // Gepunktet weiter zum nächsten Bild: dazwischen fehlen Kommentare.
            ThreadLine.Margin = new(0, 50, 0, 0);
            var row = new Grid { Height = 40, ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new() { Width = new(44) });
            row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            row.Children.Add(new Microsoft.UI.Xaml.Shapes.Line
            {
                X1 = 1, X2 = 1, Y1 = 2, Y2 = 52, Width = 2, StrokeThickness = 2, StrokeDashArray = [1, 2],
                Stroke = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            });
            var all = new HyperlinkButton { Content = Texts.ShowWholeThread, Padding = new(0, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(all, 1);
            all.Click += (_, _) => App.ShowThread(post.AtUri);
            row.Children.Add(all);
            CommentsPanel.Children.Add(row);
        }
        for (var i = 0; i < post.Comments.Count; i++)
        {
            var view = new PostView { nested = true, lineBelow = i < post.Comments.Count - 1 };
            view.Surface.Padding = new(0, 12, 0, 0);
            view.Surface.BorderThickness = new(0);
            view.Post = post.Comments[i];
            CommentsPanel.Children.Add(view);
        }
    }

    private void OnOpenPost(object sender, RoutedEventArgs e) { if (Post is Post post) App.ShowThread(post.AtUri); }

    private async void OnOpenCard(object sender, RoutedEventArgs e) { if ((Post as Post)?.Card is { } card) await App.OpenAsync(card.Uri); }

    private void OnOpenQuote(object sender, RoutedEventArgs e) { if ((Post as Post)?.Quote is { } quote) App.ShowThread(quote.AtUri); }
}
