using System.Runtime.InteropServices;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Editor für einen neuen Beitrag, als Fenster über der App. Links und Hashtags werden anklickbar.</summary>
public sealed partial class ComposeView : UserControl
{
    private bool sending;
    private readonly List<ImageUpload> images = [];

    public ComposeView()
    {
        InitializeComponent();
        LanguageBox.ItemsSource = PostLanguages.Available;
        OnTextChanged(this, null);
    }

    public event Action? Closed;

    /// <summary>Öffnet den Editor, auf Wunsch gleich mit der Bildauswahl.</summary>
    public void Open(bool pickImages = false)
    {
        LanguageBox.SelectedItem = PostLanguages.Available.FirstOrDefault(l => l.Code == App.Store.Settings.ReplyLanguage) ?? PostLanguages.Available[0];
        ShowAuthor();
        DispatcherQueue.TryEnqueue(() =>
        {
            PostBox.Focus(FocusState.Programmatic);
            if (pickImages) OnAddImages(this, new RoutedEventArgs());
        });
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
        Remaining.Text = (PostActions.MaxLength - length).ToString(Texts.Culture);
        Remaining.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            length > PostActions.MaxLength ? "SystemFillColorCriticalBrush" : "TextFillColorSecondaryBrush"];
        ShowLength(length);
        SendButton.IsEnabled = !sending && (length > 0 || images.Count > 0) && length <= PostActions.MaxLength;
        ImageButton.IsEnabled = !sending && images.Count < PostActions.MaxImages;
    }

    private void ShowLength(int length)
    {
        var over = length > PostActions.MaxLength;
        LengthBar.Width = ToolBar.ActualWidth * Math.Min(1.0, (double)length / PostActions.MaxLength);
        LengthBar.Background = over ? TooLong : (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorSuccessBrush"];
    }

    // Kräftiges Rot statt des hellen Systemtons im dunklen Design.
    private static readonly Microsoft.UI.Xaml.Media.SolidColorBrush TooLong = new(Windows.UI.Color.FromArgb(255, 0xC4, 0x2B, 0x1C));

    private void OnToolBarSize(object sender, SizeChangedEventArgs e) => ShowLength(Facets.Length(PostBox.Text));

    /// <summary>Fragt nach, wenn schon etwas geschrieben ist. Auch für Esc.</summary>
    public async void Discard()
    {
        if (sending) return;
        if ((PostBox.Text.Trim().Length > 0 || images.Count > 0) && !await Confirm.AskAsync(this, Texts.Discard, Texts.DiscardQuestion, Texts.Discard)) return;
        Close();
    }

    private void OnDiscard(object sender, RoutedEventArgs e) => Discard();

    private void Close()
    {
        PostBox.Text = "";
        images.Clear();
        Attachments.Children.Clear();
        AttachNote.Visibility = Visibility.Collapsed;
        OnTextChanged(this, null);
        Closed?.Invoke();
    }

    private async void OnAddImages(object sender, RoutedEventArgs e)
    {
        var picker = new Windows.Storage.Pickers.FileOpenPicker
        {
            // Windows merkt sich je Kennung den zuletzt benutzten Ordner, für Videos kommt eine eigene.
            ViewMode = Windows.Storage.Pickers.PickerViewMode.Thumbnail, SettingsIdentifier = "EUforia.Images",
            SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.PicturesLibrary,
        };
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
        foreach (var extension in ImagePrep.Extensions) picker.FileTypeFilter.Add(extension);
        var files = await PickAsync(picker);
        if (files is not { Count: > 0 }) return;

        var room = PostActions.MaxImages - images.Count;
        ShowNote(files.Count > room ? Texts.ImagesMax : Texts.Preparing);
        ImageButton.IsEnabled = SendButton.IsEnabled = false;
        try
        {
            foreach (var file in files.Take(room))
            {
                var image = await ImagePrep.PrepareAsync(file);
                images.Add(image);
                Attachments.Children.Add(Thumbnail(image));
            }
            if (files.Count <= room) AttachNote.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) { ShowNote(ex is EUforiaException ? ex.Message : Texts.ImageUnreadable); }
        finally { OnTextChanged(this, null); }
    }

    private static async Task<IReadOnlyList<Windows.Storage.StorageFile>> PickAsync(Windows.Storage.Pickers.FileOpenPicker picker)
    {
#if DEBUG
        // Für Oberflächentests ohne Dateidialog: --image Pfad, mehrfach möglich. Testfenster öffnen nie einen Dialog.
        var args = Environment.GetCommandLineArgs();
        if (Source.Demo && args.Contains("--background"))
        {
            var paths = args.Zip(args.Skip(1)).Where(p => p.First == "--image").Select(p => p.Second);
            return await Task.WhenAll(paths.Select(p => Windows.Storage.StorageFile.GetFileFromPathAsync(p).AsTask()));
        }
#endif
        return await picker.PickMultipleFilesAsync();
    }

    private void ShowNote(string text)
    {
        AttachNote.Text = text;
        AttachNote.Visibility = Visibility.Visible;
    }

    // Vorschau mit Knopf für den Alternativtext und zum Entfernen.
    private Grid Thumbnail(ImageUpload image)
    {
        var picture = new BitmapImage { DecodePixelWidth = 200 };
        using (var stream = new MemoryStream(image.Data)) _ = picture.SetSourceAsync(stream.AsRandomAccessStream());
        var cell = new Grid { Width = 100, Height = 100, CornerRadius = new CornerRadius(8) };
        cell.Children.Add(new Image { Source = picture, Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill });

        var remove = Overlay(new FontIcon { Glyph = "\uE711", FontSize = 12 }, Texts.RemoveImage);
        remove.HorizontalAlignment = HorizontalAlignment.Right;
        remove.VerticalAlignment = VerticalAlignment.Top;
        remove.Click += (_, _) =>
        {
            images.Remove(image);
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
        altBox.TextChanged += (_, _) =>
        {
            var index = images.IndexOf(images.FirstOrDefault(i => ReferenceEquals(i.Data, image.Data))!);
            if (index >= 0) images[index] = images[index] with { Alt = altBox.Text };
            alt.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
                altBox.Text.Trim().Length > 0 ? "AccentFillColorDefaultBrush" : "SmokeFillColorDefaultBrush"];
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

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (sending || !SendButton.IsEnabled) return;
        sending = true;
        PostBox.IsEnabled = SendButton.IsEnabled = false;
        try
        {
            var language = ((PostLanguage)LanguageBox.SelectedItem).Code;
            // TextBox trennt Zeilen mit "\r".
            var post = await App.Actions.PublishAsync(PostBox.Text.Replace('\r', '\n'), language, null, await Source.OwnProfileAsync(), Source.CurrentDid!, images.ToList());
            if (App.Store.Settings.ReplyLanguage != language) App.Store.SaveSettings(App.Store.Settings with { ReplyLanguage = language });
            Close();
            App.ShowNotice(Texts.Published, Texts.ShowPost, () => App.ShowThread(post.AtUri));
        }
        catch (Exception ex) { App.ShowError(ex); }
        finally
        {
            sending = false;
            PostBox.IsEnabled = true;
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
