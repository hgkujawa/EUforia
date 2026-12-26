using System.Runtime.InteropServices;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;

namespace EUforia.Views;

/// <summary>Editor für einen neuen Beitrag, als Fenster über der App. Links und Hashtags werden anklickbar.</summary>
public sealed partial class ComposeView : UserControl
{
    private bool sending;
    // Solange Bilder umgerechnet werden, darf der Beitrag nicht ohne sie hinausgehen.
    private bool preparing;
    private readonly List<ImageUpload> images = [];
    private VideoUpload? video;

    public ComposeView()
    {
        InitializeComponent();
        MentionPopup.Attach(PostBox);
        PostBox.PreviewKeyDown += OnPasteKey;
        // Das Menü kommt aus der Vorlage des Textfelds und ist erst danach da.
        PostBox.Loaded += (_, _) =>
        {
            if (PostBox.ContextFlyout is not TextCommandBarFlyout menu) return;
            menu.Opening -= OnTextMenuOpening;
            menu.Opening += OnTextMenuOpening;
        };
        var gifName = GifPicker.Available ? Texts.AddGif : Texts.GifSoon;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(GifButton, gifName);
        ToolTipService.SetToolTip(GifButton, gifName);
        CreateWarnings();
        Interactions.Changed += _ => ShowInteractions();
        OnTextChanged(this, null);
    }

    public event Action? Closed;

    /// <summary>Ein Kommentar wurde veröffentlicht, damit die offene Unterhaltung ihn zeigen kann.</summary>
    public static event Action<Post, Post>? Replied;

    private Post? replyTo;
    private Post? quoting;

    /// <summary>Öffnet den Editor, auf Wunsch gleich mit der Bildauswahl, als Kommentar zu replyTo oder mit quote als Zitat.</summary>
    public void Open(bool pickImages = false, Post? replyTo = null, Post? quote = null)
    {
        this.replyTo = replyTo;
        quoting = quote;
        QuoteBox.Visibility = quote is null ? Visibility.Collapsed : Visibility.Visible;
        if (quote is not null)
        {
            QuoteAuthor.Text = $"{quote.AuthorName} @{quote.AuthorHandle}";
            QuoteText.Text = string.Concat(quote.Text.Select(s => s.Text));
            QuoteText.Visibility = QuoteText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            QuoteImage.Source = quote.Images.Count > 0 && !quote.HasSensitiveMedia ? new BitmapImage(quote.Images[0].Thumb) { DecodePixelWidth = 144 } : null;
            QuoteImage.Visibility = QuoteImage.Source is null ? Visibility.Collapsed : Visibility.Visible;
        }
        ReplyPreview.Visibility = replyTo is null ? Visibility.Collapsed : Visibility.Visible;
        if (replyTo is not null)
        {
            ReplyAvatar.DisplayName = replyTo.AuthorName;
            ReplyAvatar.ProfilePicture = replyTo.Avatar is null ? null : new BitmapImage(replyTo.Avatar) { DecodePixelWidth = 88 };
            ReplyAuthor.Text = replyTo.AuthorName;
            ReplyText.Text = string.Concat(replyTo.Text.Select(s => s.Text));
        }
        PostBox.PlaceholderText = quote is not null ? Texts.WriteQuote : replyTo is null ? Texts.WhatsUp : Texts.WriteReply;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PostBox, replyTo is null ? Texts.NewPost : Texts.WriteReply);
        SendButton.Content = replyTo is null ? Texts.Publish : Texts.CommentAction;
        // Wer kommentieren darf, legt nur der Beitrag fest, der den Thread beginnt.
        InteractionButton.Visibility = replyTo is null ? Visibility.Visible : Visibility.Collapsed;
        SetLanguages(App.Store.Settings.ReplyLanguage);
        ShowAuthor();
        // Ein Zitat lässt sich auch ohne eigenen Text veröffentlichen.
        OnTextChanged(this, null);
        // Jeder neue Beitrag beginnt mit der Voreinstellung aus den Einstellungen.
        Interactions.Value = App.Store.Settings.Interactions;
        ShowInteractions();
        DispatcherQueue.TryEnqueue(() =>
        {
            PostBox.Focus(FocusState.Programmatic);
            if (pickImages) OnAddImages(this, new RoutedEventArgs());
        });
    }

#if DEBUG
    internal async void Type(string text)
    {
        await Task.Delay(1000);
        PostBox.Text = text;
        PostBox.SelectionStart = text.Length;
        // --paste <Bild>: einmal als Bild und einmal als Datei einfügen, ohne die Zwischenablage des Nutzers anzufassen.
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "--paste") is var at and >= 0 && at + 1 < args.Length)
        {
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(args[at + 1]);
            var bitmap = new DataPackage();
            bitmap.SetBitmap(Windows.Storage.Streams.RandomAccessStreamReference.CreateFromFile(file));
            await PasteImagesAsync(bitmap.GetView());
            var files = new DataPackage();
            files.SetStorageItems([file]);
            await PasteImagesAsync(files.GetView());
        }
    }
#endif

    // Die Sprachen des Beitrags als Kürzel mit Komma, leer für "nicht festgelegt".
    private string languages = "";

    private void SetLanguages(string codes)
    {
        languages = codes;
        var chosen = PostLanguages.Split(codes).Select(c => new PostLanguage(c)).ToList();
        // Bei mehreren reichen die Kürzel, sonst wird der Knopf zu breit.
        LanguageButton.Content = chosen.Count switch { 0 => Texts.NoLanguage, 1 => chosen[0].Name, _ => string.Join(", ", chosen.Select(l => l.Code.ToUpperInvariant())) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(LanguageButton,
            $"{Texts.PostLanguage}: {(chosen.Count == 0 ? Texts.NoLanguage : string.Join(", ", chosen.Select(l => l.Name)))}");
    }

    private void OnLanguagesOpening(object sender, object e)
    {
        LanguageChoices.Children.Clear();
        var boxes = new List<(CheckBox Box, string Code)>();
        // Gewählte zuerst, dann die Sprachen der Timeline, danach alle anderen.
        var chosen = PostLanguages.Split(languages);
        foreach (var language in PostLanguages.Available
            .OrderBy(l => chosen.Contains(l.Code) ? 0 : App.Store.Settings.Languages.Contains(l.Code) ? 1 : 2))
        {
            var box = new CheckBox { Content = language.Name, IsChecked = chosen.Contains(language.Code) };
            box.Click += (_, _) =>
            {
                var codes = PostLanguages.Split(languages).Where(c => c != language.Code);
                SetLanguages(string.Join(",", box.IsChecked == true ? codes.Append(language.Code) : codes));
                Limit();
            };
            boxes.Add((box, language.Code));
            LanguageChoices.Children.Add(box);
        }
        Limit();

        void Limit()
        {
            var full = PostLanguages.Split(languages).Count >= PostLanguages.MaxPerPost;
            foreach (var (box, _) in boxes) box.IsEnabled = !full || box.IsChecked == true;
        }
    }

    // Selbst gesetzte Warnungen: die Kennzeichnungen von Bluesky. Von den ersten dreien gilt höchstens eine.
    private readonly List<(CheckBox Box, string Label, string Name)> warnings = [];

    private void CreateWarnings()
    {
        WarningChoices.Children.Add(new TextBlock { Text = Texts.ContentWarningHint, TextWrapping = TextWrapping.Wrap });
        Group(Texts.AdultContentTitle, true, ("sexual", Texts.LabelSuggestive), ("nudity", Texts.LabelNudity), ("porn", Texts.LabelAdult));
        Group(Texts.Other, false, ("graphic-media", Texts.LabelGraphic));

        void Group(string title, bool onlyOne, params (string Label, string Name)[] choices)
        {
            WarningChoices.Children.Add(new TextBlock { Text = title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new(0, 12, 0, 4) });
            var group = new List<CheckBox>();
            foreach (var (label, name) in choices)
            {
                var box = new CheckBox { Content = name };
                box.Checked += (_, _) =>
                {
                    if (onlyOne) foreach (var other in group.Where(b => b != box)) other.IsChecked = false;
                    ShowWarnings();
                };
                box.Unchecked += (_, _) => ShowWarnings();
                group.Add(box);
                warnings.Add((box, label, name));
                WarningChoices.Children.Add(box);
            }
        }
    }

    private bool HasMedia => images.Count > 0 || video is not null || gif is not null;

    private void ShowWarnings()
    {
        // Eine Warnung gibt es nur zu Bildern, Videos und GIFs.
        WarningButton.Visibility = HasMedia ? Visibility.Visible : Visibility.Collapsed;
        var chosen = warnings.Where(w => w.Box.IsChecked == true).Select(w => w.Name).ToList();
        WarningText.Text = chosen.Count == 0 ? Texts.AddContentWarning : $"{Texts.ContentWarning}: {string.Join(", ", chosen)}";
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(WarningButton, WarningText.Text);
    }

    private void ShowInteractions()
    {
        var value = Interactions.Value;
        InteractionText.Text = value.AllowQuotes ? value.Summary : $"{value.Summary}, {Texts.NoQuotes}";
    }

    private async void ShowAuthor()
    {
        AuthorName.Text = App.Account.Session?.Handle ?? "";
        if (await App.TryGetProfileAsync() is not { } profile) return;
        Avatar.DisplayName = profile.Name;
        AuthorName.ShowText(profile.Name);
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 88 };
    }

    private void OnTextChanged(object sender, TextChangedEventArgs? e)
    {
        var length = Facets.Length(PostBox.Text);
        // Längere Texte werden zu einem Beitrag in mehreren Teilen, jeder weitere als eigene Antwort darunter.
        var parts = length > PostActions.MaxLength ? LongPosts.Split(PostBox.Text).Count : 1;
        var tooMany = parts > LongPosts.MaxParts;
        Remaining.Text = parts > 1 ? (tooMany ? Texts.TooManyParts : Texts.PartsCount(parts)) : (PostActions.MaxLength - length).ToString(Texts.Culture);
        Remaining.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            tooMany ? "SystemFillColorCriticalBrush" : "TextFillColorSecondaryBrush"];
        ShowLength(length);
        ShowDraftsButton();
        UpdateLinkCard();
        ShowWarnings();
        // Bluesky erlaubt in einem Beitrag entweder Bilder oder ein Video.
        SendButton.IsEnabled = !sending && !preparing && (length > 0 || images.Count > 0 || video is not null || gif is not null || quoting is not null) && !tooMany;
        // Mehr Platz für die Bilder, der Text darf trotzdem wachsen.
        PostBox.MinHeight = Attachments.Children.Count > 0 ? 80 : 160;
        ImageButton.IsEnabled = !sending && !preparing && video is null && gif is null && images.Count < PostActions.MaxImages;
        VideoButton.IsEnabled = !sending && !preparing && video is null && gif is null && images.Count == 0;
        GifButton.IsEnabled = !sending && !preparing && GifPicker.Available && video is null && gif is null && images.Count == 0;
    }

    private void ShowLength(int length)
    {
        // Bei mehreren Teilen zeigt der Balken, wie voll der letzte Teil ist.
        var over = length > PostActions.MaxLength && LongPosts.Split(PostBox.Text).Count > LongPosts.MaxParts;
        var last = length > PostActions.MaxLength ? Facets.Length(LongPosts.Split(PostBox.Text)[^1]) : length;
        LengthBar.Width = ToolBar.ActualWidth * Math.Min(1.0, (double)last / PostActions.MaxLength);
        LengthBar.Background = over ? TooLong : (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            length > PostActions.MaxLength ? "SystemFillColorAttentionBrush" : "SystemFillColorSuccessBrush"];
    }

    // Kräftiges Rot statt des hellen Systemtons im dunklen Design.
    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush TooLong = new(Windows.UI.Color.FromArgb(255, 0xC4, 0x2B, 0x1C));

    private void OnToolBarSize(object sender, SizeChangedEventArgs e) => ShowLength(Facets.Length(PostBox.Text));

    /// <summary>Fragt nach, wenn schon etwas geschrieben ist. Auch für Esc.</summary>
    public async void Discard()
    {
        if (sending) return;
        var text = PostBox.Text.Trim();
        var media = images.Count > 0 || video is not null || gif is not null;
        if (text.Length > 0 && replyTo is null && quoting is null)
        {
            // Neue Beiträge lassen sich als Entwurf aufheben; Kommentare und Zitate gehören zu ihrem Beitrag und werden nur verworfen.
            var question = media ? $"{Texts.SaveDraftQuestion} {Texts.SaveDraftMediaNote}" : Texts.SaveDraftQuestion;
            switch (await Confirm.ChooseAsync(this, Texts.Discard, question, Texts.SaveDraft, Texts.Discard))
            {
                case ContentDialogResult.None: return;
                case ContentDialogResult.Primary:
                    var settings = App.Store.Settings;
                    var draft = new Draft(PostBox.Text, languages, DateTime.Now);
                    App.Store.SaveSettings(settings with { Drafts = [draft, .. settings.Drafts.Take(Draft.Max - 1)] });
                    App.ShowNotice(Texts.DraftSaved);
                    break;
            }
        }
        else if ((text.Length > 0 || media) && !await Confirm.AskAsync(this, Texts.Discard, Texts.DiscardQuestion, Texts.Discard)) return;
        Close();
    }

    private void OnDiscard(object sender, RoutedEventArgs e) => Discard();

    private void Close()
    {
        PostBox.Text = "";
        images.Clear();
        video = null;
        gif = null;
        gifStill = null;
        foreach (var warning in warnings) warning.Box.IsChecked = false;
        Attachments.Children.Clear();
        dismissedLinks.Clear();
        ClearLinkCard();
        AttachNote.Visibility = Visibility.Collapsed;
        OnTextChanged(this, null);
        Closed?.Invoke();
    }

    // Ein GIF geht wie in Bluesky als Linkkarte mit, statt Bildern, Video oder Linkvorschau.
    private GifItem? gif;
    private string gifAlt = "";
    private ImageUpload? gifStill;

    private async void OnAddGif(object sender, RoutedEventArgs e)
    {
        if (await GifPicker.ShowAsync(this) is not { } item) return;
        ImageButton.IsEnabled = VideoButton.IsEnabled = GifButton.IsEnabled = SendButton.IsEnabled = false;
        try
        {
            gif = item;
            gifAlt = "";
            gifStill = null;
            // Das Standbild wird zum Vorschaubild der Karte, wie bei Bluesky; ohne Bild geht das GIF trotzdem.
            try
            {
                if (item.StillUrl is { } still && await LinkCards.FetchImageAsync(still, CancellationToken.None) is { } data)
                    gifStill = await ImagePrep.PrepareAsync(data, 1000);
            }
            catch (Exception) { }
            var cell = Thumbnail(new BitmapImage(new Uri(item.PreviewUrl)), Texts.RemoveGif, () => { gif = null; gifStill = null; }, alt => gifAlt = alt);
            cell.Width = Math.Clamp(100.0 * item.Width / Math.Max(1, item.Height), 60, 200);
            Attachments.Children.Add(cell);
            AttachNote.Visibility = Visibility.Collapsed;
        }
        finally { OnTextChanged(this, null); }
    }

    // Linkkarte: der erste Link im Text, nach einer kurzen Pause beim Tippen geladen.
    private LinkDraft? linkCard;
    private ImageUpload? linkImage;
    private string? linkFor;
    private CancellationTokenSource? linkLoad;
    private readonly HashSet<string> dismissedLinks = [];

    private async void UpdateLinkCard()
    {
        var link = images.Count == 0 && video is null && gif is null ? LinkCards.FirstLink(PostBox.Text) : null;
        if (link is not null && dismissedLinks.Contains(link)) link = null;
        if (link == linkFor) { LinkCardBox.Visibility = link is not null && (linkCard is not null || linkLoad is not null) ? Visibility.Visible : Visibility.Collapsed; return; }
        ClearLinkCard();
        if (link is null) return;
        linkFor = link;
        var load = linkLoad = new CancellationTokenSource();
        try
        {
            await Task.Delay(700, load.Token);
            LinkTitle.Text = link;
            LinkDescription.Text = LinkDomain.Text = "";
            LinkLoading.IsActive = true;
            LinkCardBox.Visibility = Visibility.Visible;
            var card = await Source.LinkCardAsync(link, load.Token);
            if (card is null) { ClearLinkCard(); linkFor = link; return; }
            linkCard = card;
            LinkTitle.Text = card.Title;
            LinkDescription.Text = card.Description;
            LinkDescription.Visibility = card.Description.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            LinkDomain.Text = card.Domain;
            if (card.ImageUrl is { } imageUrl && await LinkCards.FetchImageAsync(imageUrl, load.Token) is { } data)
            {
                linkImage = await ImagePrep.PrepareAsync(data, 1000);
                var picture = new BitmapImage();
                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(linkImage.Data));
                stream.Seek(0);
                await picture.SetSourceAsync(stream);
                if (!load.IsCancellationRequested) LinkImage.Source = picture;
            }
        }
        catch (Exception) when (load.IsCancellationRequested) { }
        catch (Exception)
        {
            // Ohne Karte geht der Link trotzdem mit; ein Fehler beim Bild lässt die Karte ohne Bild.
            if (linkCard is null) { ClearLinkCard(); linkFor = link; }
        }
        finally
        {
            if (linkLoad == load) { LinkLoading.IsActive = false; linkLoad = null; }
        }
    }

    private void ClearLinkCard()
    {
        linkLoad?.Cancel();
        linkLoad = null;
        linkCard = null;
        linkImage = null;
        linkFor = null;
        LinkImage.Source = null;
        LinkLoading.IsActive = false;
        LinkCardBox.Visibility = Visibility.Collapsed;
    }

    private void OnRemoveLinkCard(object sender, RoutedEventArgs e)
    {
        if (linkFor is not null) dismissedLinks.Add(linkFor);
        ClearLinkCard();
        UpdateLinkCard();
    }

    /// <summary>Die Entwürfe zeigt der Kopf nur, solange noch nichts geschrieben ist.</summary>
    private void ShowDraftsButton()
    {
        var count = App.Store.Settings.Drafts.Count;
        DraftsButton.Visibility = replyTo is null && quoting is null && count > 0 && PostBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        DraftsButton.Content = Texts.DraftsCount(count);
    }

    private void OnDrafts(object sender, RoutedEventArgs e)
    {
        var menu = new MenuFlyout();
        foreach (var draft in App.Store.Settings.Drafts)
        {
            var item = new MenuFlyoutItem { Text = $"{draft.Preview}   ·   {draft.Saved.ToString("d MMM, HH:mm", Texts.Culture)}" };
            item.Click += (_, _) =>
            {
                var settings = App.Store.Settings;
                App.Store.SaveSettings(settings with { Drafts = [.. settings.Drafts.Where(d => d != draft)] });
                SetLanguages(draft.Language);
                PostBox.Text = draft.Text;
                PostBox.SelectionStart = PostBox.Text.Length;
                PostBox.Focus(FocusState.Programmatic);
            };
            menu.Items.Add(item);
        }
        menu.Items.Add(new MenuFlyoutSeparator());
        var clear = new MenuFlyoutItem { Text = Texts.DeleteAllDrafts, Icon = new FontIcon { Glyph = "\uE74D" } };
        clear.Click += async (_, _) =>
        {
            if (!await Confirm.AskAsync(this, Texts.Drafts, Texts.DeleteAllDrafts + "?", Texts.DeleteAllDrafts)) return;
            App.Store.SaveSettings(App.Store.Settings with { Drafts = [] });
            ShowDraftsButton();
        };
        menu.Items.Add(clear);
        menu.ShowAt(DraftsButton);
    }

    private async void OnAddImages(object sender, RoutedEventArgs e)
    {
        var files = await PickAsync("EUforia.Images", Windows.Storage.Pickers.PickerLocationId.PicturesLibrary, ImageTypes, "--image", multiple: true);
        if (files is { Count: > 0 }) await AddImageFilesAsync(files);
    }

    // Strg+V oder Umschalt+Einfg: Liegt Text in der Zwischenablage, fügt ihn das Textfeld wie gewohnt selbst ein.
    private async void OnPasteKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        var paste = e.Key == Windows.System.VirtualKey.V && IsDown(Windows.System.VirtualKey.Control) && !IsDown(Windows.System.VirtualKey.Menu)
            || e.Key == Windows.System.VirtualKey.Insert && IsDown(Windows.System.VirtualKey.Shift);
        if (!paste || ClipboardImages() is not { } content) return;
        e.Handled = true;
        await PasteImagesAsync(content);

        static bool IsDown(Windows.System.VirtualKey key) =>
            Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    // Das Menü des Textfelds kennt nur Text, darum kommt "Bild einfügen" bei Bedarf dazu.
    private void OnTextMenuOpening(object? sender, object e)
    {
        // Windows teilt das Menü unter allen Textfeldern.
        if (sender is not TextCommandBarFlyout menu || menu.Target != PostBox || ClipboardImages() is not { } content) return;
        var item = new AppBarButton { Label = Texts.PasteImage, Icon = new FontIcon { Glyph = "\uE77F" } };
        item.Click += async (_, _) =>
        {
            menu.Hide();
            await PasteImagesAsync(content);
        };
        menu.SecondaryCommands.Add(item);
    }

    private static DataPackageView? ClipboardImages()
    {
        // Ein anderes Programm kann die Zwischenablage gerade festhalten.
        try
        {
            var content = Clipboard.GetContent();
            return !content.Contains(StandardDataFormats.Text) && (content.Contains(StandardDataFormats.Bitmap) || content.Contains(StandardDataFormats.StorageItems)) ? content : null;
        }
        catch (Exception) { return null; }
    }

    /// <summary>Nimmt Bilder, PDF-Dateien oder ein Video an, die man auf die Fläche zieht. open macht den Editor vorher auf und sagt, ob das ging.</summary>
    public void AcceptDrops(UIElement area, Func<bool>? open = null)
    {
        area.AllowDrop = true;
        // Das Textfeld nimmt nur Text und weist Dateien ab. Darum entscheidet die Fläche auch dann noch, wenn es schon geantwortet hat.
        area.AddHandler(UIElement.DragEnterEvent, new DragEventHandler(Over), true);
        area.AddHandler(UIElement.DragOverEvent, new DragEventHandler(Over), true);
        area.AddHandler(UIElement.DropEvent, new DragEventHandler(Drop), true);

        void Over(object sender, DragEventArgs e)
        {
            if (!HasFiles(e.DataView)) return;
            e.Handled = true;
            var room = open is not null || ImageButton.IsEnabled || VideoButton.IsEnabled;
            e.AcceptedOperation = room ? DataPackageOperation.Copy : DataPackageOperation.None;
            if (room) e.DragUIOverride.Caption = open is null ? Texts.DropHere : Texts.NewPost;
        }

        async void Drop(object sender, DragEventArgs e)
        {
            if (!HasFiles(e.DataView)) return;
            e.Handled = true;
            e.AcceptedOperation = DataPackageOperation.Copy;
            if (open?.Invoke() == false) return;
            var deferral = e.GetDeferral();
            try { await DropAsync(e.DataView, deferral.Complete); }
            catch (Exception) { ShowNote(Texts.ImageUnreadable); }
        }

        static bool HasFiles(DataPackageView content) => content.Contains(StandardDataFormats.StorageItems) || content.Contains(StandardDataFormats.Bitmap);
    }

    // received gibt das andere Programm frei, sobald seine Daten gelesen sind.
    private async Task DropAsync(DataPackageView content, Action received)
    {
        try
        {
            if (content.Contains(StandardDataFormats.StorageItems))
            {
                var files = (await content.GetStorageItemsAsync()).OfType<Windows.Storage.StorageFile>().ToList();
                received();
                received = () => { };
                if (files.Any(f => ImageTypes.Contains(f.FileType, StringComparer.OrdinalIgnoreCase))) await AddImageFilesAsync(files);
                else if (files.FirstOrDefault(f => VideoTypes.ContainsKey(f.FileType)) is { } film)
                {
                    if (VideoButton.IsEnabled) await AttachVideoAsync(film, trim: false, replace: null);
                    else ShowNote(Texts.ImagesOrVideo);
                }
                else ShowNote(Texts.DropUnsupported);
            }
            else await PasteImagesAsync(content);
        }
        finally { received(); }
    }

    private static readonly string[] ImageTypes = [.. ImagePrep.Extensions, PdfPages.Extension];

    private async Task AddImageFilesAsync(IEnumerable<Windows.Storage.StorageFile> files)
    {
        if (!ImageButton.IsEnabled)
        {
            ShowNote(images.Count >= PostActions.MaxImages ? Texts.ImagesMax : Texts.ImagesOrVideo);
            return;
        }
        try
        {
            var found = await PdfPages.ExpandAsync(files.Where(f => ImageTypes.Contains(f.FileType, StringComparer.OrdinalIgnoreCase)));
            if (found.Count > 0) await AttachImagesAsync(found);
            else ShowNote(Texts.NoImageToPaste);
        }
        catch (Exception ex) { ShowNote(ex is EUforiaException ? ex.Message : Texts.ImageUnreadable); }
    }

    /// <summary>Hängt kopierte Bilder an: ein Bild aus einem Programm oder Bilddateien aus dem Explorer.</summary>
    internal async Task PasteImagesAsync(DataPackageView content)
    {
        if (!ImageButton.IsEnabled)
        {
            if (images.Count >= PostActions.MaxImages) ShowNote(Texts.ImagesMax);
            return;
        }
        try
        {
            if (content.Contains(StandardDataFormats.StorageItems))
                await AddImageFilesAsync((await content.GetStorageItemsAsync()).OfType<Windows.Storage.StorageFile>());
            else
            {
                var bitmap = await content.GetBitmapAsync();
                await AttachImagesAsync([() => ImagePrep.PrepareAsync(bitmap)]);
            }
        }
        catch (Exception ex) { ShowNote(ex is EUforiaException ? ex.Message : Texts.ImageUnreadable); }
    }

    private async Task AttachImagesAsync(IReadOnlyList<Func<Task<ImageUpload>>> sources)
    {
        var room = PostActions.MaxImages - images.Count;
        ShowNote(sources.Count > room ? Texts.ImagesMax : Texts.Preparing);
        preparing = true;
        OnTextChanged(this, null);
        try
        {
            foreach (var prepare in sources.Take(room))
            {
                var image = await prepare();
                images.Add(image);
                var picture = new BitmapImage { DecodePixelWidth = 200 };
                using (var stream = new MemoryStream(image.Data)) await picture.SetSourceAsync(stream.AsRandomAccessStream());
                Attachments.Children.Add(Thumbnail(picture, Texts.RemoveImage, () => images.Remove(image),
                    alt => { if (images.IndexOf(image) is var i and >= 0) images[i] = image = image with { Alt = alt }; }, image.Alt,
                    async () => await App.ShowUploadsAsync(images, images.IndexOf(image))));
            }
            if (sources.Count > room) ShowNote(Texts.ImagesMax);
            else AttachNote.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { ShowNote(ex is EUforiaException ? ex.Message : Texts.ImageUnreadable); }
        finally
        {
            preparing = false;
            OnTextChanged(this, null);
        }
    }

    private static readonly Dictionary<string, string> VideoTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".mp4"] = "video/mp4", [".m4v"] = "video/mp4", [".mov"] = "video/quicktime", [".webm"] = "video/webm", [".mpeg"] = "video/mpeg", [".mpg"] = "video/mpeg",
    };

    private async void OnAddVideo(object sender, RoutedEventArgs e)
    {
        var files = await PickAsync("EUforia.Videos", Windows.Storage.Pickers.PickerLocationId.VideosLibrary, [.. VideoTypes.Keys], "--video", multiple: false);
        if (files is [var file]) await AttachVideoAsync(file, trim: false, replace: null);
    }

    /// <summary>Hängt ein Video an. Zu lange oder zu große Videos (oder auf Wunsch jedes) gehen erst durch den Zuschnitt.</summary>
    private async Task AttachVideoAsync(Windows.Storage.StorageFile original, bool trim, Grid? replace)
    {
        ImageButton.IsEnabled = VideoButton.IsEnabled = SendButton.IsEnabled = false;
        try
        {
            var file = original;
            var (properties, size, width, height) = await ReadVideoAsync(file);
            if (trim || properties.Duration > PostActions.MaxVideoLength || (long)size > PostActions.MaxVideoBytes)
            {
                if (await VideoTrimmer.ShowAsync(this, original, properties.Duration, width, height) is not { } trimmed) return;
                file = trimmed;
                (properties, size, width, height) = await ReadVideoAsync(file);
            }
            if (properties.Duration > PostActions.MaxVideoLength + TimeSpan.FromSeconds(1)) { ShowNote(Texts.VideoTooLong); return; }
            if ((long)size > PostActions.MaxVideoBytes) { ShowNote(Texts.VideoTooLarge); return; }
            if (replace is not null) Attachments.Children.Remove(replace);

            var path = file.Path;
            video = new VideoUpload(() => File.OpenRead(path), VideoTypes[file.FileType], width, height, "");
            var picture = new BitmapImage();
            using (var thumb = await original.GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode.VideosView, 200))
                if (thumb is not null) await picture.SetSourceAsync(thumb);
            var cell = Thumbnail(picture, Texts.RemoveVideo, () => video = null, alt => video = video! with { Alt = alt });
            // Abspielzeichen auf dunklem Kreis, damit es auch auf hellen Bildern zu sehen ist.
            cell.Children.Insert(1, new Border
            {
                Width = 40, Height = 40, CornerRadius = new CornerRadius(20),
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SmokeFillColorDefaultBrush"],
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Child = new FontIcon
                {
                    Glyph = "\uF5B0", FontSize = 18, Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
            var cut = Overlay(new FontIcon { Glyph = "\uE8C6", FontSize = 12 }, Texts.TrimVideo);
            cut.HorizontalAlignment = HorizontalAlignment.Left;
            cut.VerticalAlignment = VerticalAlignment.Top;
            cut.Click += async (_, _) => await AttachVideoAsync(original, trim: true, replace: cell);
            cell.Children.Add(cut);
            Attachments.Children.Add(cell);
            AttachNote.Visibility = Visibility.Collapsed;
        }
        catch (Exception) { ShowNote(Texts.VideoUnreadable); }
        finally { OnTextChanged(this, null); }
    }

    private static async Task<(Windows.Storage.FileProperties.VideoProperties Properties, ulong Size, int Width, int Height)> ReadVideoAsync(Windows.Storage.StorageFile file)
    {
        var properties = await file.Properties.GetVideoPropertiesAsync();
        var size = (await file.GetBasicPropertiesAsync()).Size;
        int width = (int)properties.Width, height = (int)properties.Height;
        if (properties.Orientation is Windows.Storage.FileProperties.VideoOrientation.Rotate90 or Windows.Storage.FileProperties.VideoOrientation.Rotate270)
            (width, height) = (height, width);
        return (properties, size, width, height);
    }

    internal static async Task<IReadOnlyList<Windows.Storage.StorageFile>> PickAsync(string memory, Windows.Storage.Pickers.PickerLocationId start,
        IEnumerable<string> extensions, string testSwitch, bool multiple)
    {
#if DEBUG
        // Für Oberflächentests ohne Dateidialog: --image oder --video Pfad. Testfenster öffnen nie einen Dialog.
        var args = Environment.GetCommandLineArgs();
        if (Source.Demo && args.Contains("--background"))
        {
            var paths = args.Zip(args.Skip(1)).Where(p => p.First == testSwitch).Select(p => p.Second);
            return await Task.WhenAll(paths.Select(p => Windows.Storage.StorageFile.GetFileFromPathAsync(p).AsTask()));
        }
#endif
        // Windows merkt sich je Kennung den zuletzt benutzten Ordner, getrennt für Bilder und Videos.
        var picker = new Windows.Storage.Pickers.FileOpenPicker
        {
            ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail, SettingsIdentifier = memory, SuggestedStartLocation = start,
        };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
        foreach (var extension in extensions) picker.FileTypeFilter.Add(extension);
        if (multiple) return await picker.PickMultipleFilesAsync();
        return await picker.PickSingleFileAsync() is { } file ? [file] : [];
    }

    private void ShowNote(string text)
    {
        AttachNote.Text = text;
        AttachNote.Visibility = Visibility.Visible;
        AttachNote.UpdateLayout();
        AttachNote.StartBringIntoView();
    }

    // Vorschau mit Knopf für den Alternativtext und zum Entfernen.
    private Grid Thumbnail(Microsoft.UI.Xaml.Media.ImageSource picture, string removeName, Action removed, Action<string> setAlt, string startAlt = "", Action? open = null)
    {
        var cell = new Grid { Width = 100, Height = 100, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(8) };
        var image = new Image { Source = picture, Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill };
        if (open is null) cell.Children.Add(image);
        else
        {
            var enlarge = new Button
            {
                Content = image, Padding = new Thickness(0), BorderThickness = new Thickness(0), CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(enlarge, Texts.EnlargeImage);
            ToolTipService.SetToolTip(enlarge, Texts.EnlargeImage);
            enlarge.Click += (_, _) => open();
            cell.Children.Add(enlarge);
        }

        var remove = Overlay(new FontIcon { Glyph = "\uE711", FontSize = 12 }, removeName);
        remove.HorizontalAlignment = HorizontalAlignment.Right;
        remove.VerticalAlignment = VerticalAlignment.Top;
        remove.Click += (_, _) =>
        {
            removed();
            Attachments.Children.Remove(cell);
            OnTextChanged(this, null);
        };

        var altBox = new TextBox
        {
            Header = Texts.AltTextTitle, PlaceholderText = Texts.AltTextHint, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
            Width = 320, MinHeight = 80, MaxLength = 2000,
        };
        var alt = Overlay(new TextBlock { Text = Texts.AltText, FontSize = 11, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }, Texts.AltTextTitle);
        alt.HorizontalAlignment = HorizontalAlignment.Left;
        alt.VerticalAlignment = VerticalAlignment.Bottom;
        alt.Flyout = new Flyout { Content = altBox };
        // Ein ausgefüllter Alternativtext ist am farbigen Schild zu erkennen.
        void Mark() =>
            alt.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
                altBox.Text.Trim().Length > 0 ? "AccentFillColorDefaultBrush" : "SmokeFillColorDefaultBrush"];
        altBox.Text = startAlt;
        Mark();
        altBox.TextChanged += (_, _) =>
        {
            setAlt(altBox.Text);
            Mark();
        };

        cell.Children.Add(remove);
        cell.Children.Add(alt);
        return cell;
    }

    private static Button Overlay(object content, string name)
    {
        var button = new Button
        {
            Content = content, Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(4), MinWidth = 0, MinHeight = 0,
            CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(0),
            Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SmokeFillColorDefaultBrush"],
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    // Öffnet die Emoji-Auswahl von Windows, wie Win+Punkt.
    private void OnEmoji(object sender, RoutedEventArgs e)
    {
        PostBox.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(() =>
        {
            // Die Tasten gehen an das aktive Fenster, also nur, wenn das EUforia ist.
            if (GetForegroundWindow() != App.WindowHandle) return;
            const ushort Win = 0x5B, Period = 0xBE;
            const uint Up = 2;
            Input[] keys = [Key(Win, 0), Key(Period, 0), Key(Period, Up), Key(Win, Up)];
            SendInput((uint)keys.Length, keys, Marshal.SizeOf<Input>());
        });

        static Input Key(ushort key, uint flags) => new() { Type = 1, Keyboard = new() { Key = key, Flags = flags } };
    }

    private void ShowStep(PublishStep step)
    {
        SendingText.Text = step.Text;
        SendingProgress.IsIndeterminate = step.Done is null;
        SendingProgress.Value = step.Done ?? 0;
        // Kurze Beiträge ohne Medien sind sofort fertig, dort bliebe zum Abbrechen keine Zeit.
        if (sending && step.CanCancel && CancelButton.Visibility == Visibility.Collapsed)
        {
            LanguageButton.Visibility = Remaining.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Visible;
        }
        CancelButton.IsEnabled = step.CanCancel && cancel is { IsCancellationRequested: false };
    }

    private CancellationTokenSource? cancel;

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        CancelButton.IsEnabled = false;
        cancel?.Cancel();
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (sending || !SendButton.IsEnabled) return;
        sending = true;
        PostBox.IsEnabled = SendButton.IsEnabled = ImageButton.IsEnabled = VideoButton.IsEnabled = GifButton.IsEnabled = EmojiButton.IsEnabled = false;
        // Während des Sendens ändert sich am Beitrag nichts mehr.
        Body.IsHitTestVisible = Buttons.IsHitTestVisible = false;
        cancel = new();
        AttachNote.Visibility = Visibility.Collapsed;
        ShowStep(new(Texts.Publishing(replyTo is not null), CanCancel: false));
        // Unsichtbar statt entfernt, damit die Zeile ihre Höhe behält.
        Buttons.Opacity = 0;
        SendingPanel.Visibility = Visibility.Visible;
        try
        {
            var language = languages;
            // TextBox trennt Zeilen mit "\r".
            var parent = replyTo;
            var post = await App.Actions.PublishLongAsync(LongPosts.Cut(PostBox.Text.Replace('\r', '\n')), language, parent, await Source.OwnProfileAsync(), Source.CurrentDid!, images.ToList(), video,
                new Progress<PublishStep>(ShowStep), Interactions.Value,
                gif is not null ? gif.ToLinkDraft(gifAlt) : images.Count == 0 && video is null ? linkCard : null,
                gif is not null ? gifStill : images.Count == 0 && video is null ? linkImage : null, quoting,
                HasMedia ? warnings.Where(w => w.Box.IsChecked == true).Select(w => w.Label).ToList() : null, cancel.Token);
            if (App.Store.Settings.ReplyLanguage != language) App.Store.SaveSettings(App.Store.Settings with { ReplyLanguage = language });
            Close();
            if (parent is not null)
            {
                Replied?.Invoke(post, parent);
                App.ShowNotice(Texts.CommentPublished, Texts.ShowPost, () => App.ShowThread(post.AtUri));
            }
            else App.ShowNotice(Texts.Published, Texts.ShowPost, () => App.ShowThread(post.AtUri));
        }
        // Abgebrochen: Text und Bilder bleiben zum Weiterschreiben stehen.
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            App.ShowError(ex);
        }
        finally
        {
            sending = false;
            Body.IsHitTestVisible = Buttons.IsHitTestVisible = PostBox.IsEnabled = EmojiButton.IsEnabled = true;
            CancelButton.Visibility = Visibility.Collapsed;
            LanguageButton.Visibility = Remaining.Visibility = Visibility.Visible;
            SendingPanel.Visibility = Visibility.Collapsed;
            Buttons.Opacity = 1;
            OnTextChanged(this, null);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint Extra;
    }

    // Die Größe muss der des größten Eingabetyps (Maus) entsprechen.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public KeyboardInput Keyboard;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}
