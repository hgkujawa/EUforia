using System.Globalization;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Dialog zum Bearbeiten des eigenen Profils: Banner, Bild, Name, Pronomen und Beschreibung.</summary>
public static class ProfileEditor
{
    // Grenzen von app.bsky.actor.profile, gezählt in Schriftzeichen (Graphemen).
    private const int MaxName = 64, MaxDescription = 256, MaxPronouns = 20;

    /// <summary>Zeigt den Dialog und speichert; true, wenn das Profil geändert wurde.</summary>
    public static async Task<bool> EditAsync(FrameworkElement owner, Profile profile)
    {
        if (owner.XamlRoot is null) return false;
        ImageChange? avatar = null, banner = null;
        // Ohne die gespeicherten Links bleiben sie unverändert, der Rest lässt sich trotzdem bearbeiten.
        IReadOnlyList<LinkEdit>? loadedLinks;
        try { loadedLinks = await Source.OwnLinksAsync(); }
        catch (Exception e) when (e is EUforiaException or HttpRequestException or System.Text.Json.JsonException) { loadedLinks = null; }

        var bannerImage = new Image { Stretch = Stretch.UniformToFill, Source = profile.Banner is null ? null : new BitmapImage(profile.Banner) };
        var bannerBox = new Border
        {
            Height = 110, CornerRadius = new(8), Background = (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"], Child = bannerImage,
        };
        var picture = new PersonPicture
        {
            Width = 72, Height = 72, DisplayName = profile.Name,
            ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 144 },
        };

        var name = Field(Texts.ProfileName, profile.Name == profile.Handle ? "" : profile.Name, MaxName, false);
        var pronouns = Field(Texts.ProfilePronouns, profile.Pronouns, MaxPronouns, false);
        var description = Field(Texts.ProfileDescription, profile.Description, MaxDescription, true);

        var dialog = new ContentDialog
        {
            XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = Texts.EditProfile,
            PrimaryButtonText = Texts.Save, CloseButtonText = Texts.Cancel, DefaultButton = ContentDialogButton.Primary,
        };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Foreground = (Brush)Application.Current.Resources["SystemFillColorCriticalBrush"] };

        void Check() => dialog.IsPrimaryButtonEnabled = name.Fits && pronouns.Fits && description.Fits;
        name.Changed = pronouns.Changed = description.Changed = Check;

        // Rechts Platz für die Bildlaufleiste, damit sie nicht über den Feldern liegt.
        var content = new StackPanel { Spacing = 12, Width = 460, Margin = new(0, 0, 20, 0) };
        content.Children.Add(new TextBlock { Text = Texts.ProfileBanner, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
        content.Children.Add(bannerBox);
        content.Children.Add(Choices(dialog, 3000, data => { banner = data; bannerImage.Source = Show(data, 920); },
            () => { banner = new ImageChange.Remove(); bannerImage.Source = null; }, error));
        var avatarRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 16 };
        avatarRow.Children.Add(picture);
        var avatarSide = new StackPanel { Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        avatarSide.Children.Add(new TextBlock { Text = Texts.ProfilePicture, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] });
        avatarSide.Children.Add(Choices(dialog, 1000, data => { avatar = data; picture.ProfilePicture = Show(data, 144); },
            () => { avatar = new ImageChange.Remove(); picture.ProfilePicture = null; }, error));
        avatarRow.Children.Add(avatarSide);
        content.Children.Add(avatarRow);
        content.Children.Add(error);
        content.Children.Add(name.Panel);
        content.Children.Add(pronouns.Panel);
        content.Children.Add(description.Panel);
        var links = loadedLinks is null ? null : new LinkList(loadedLinks);
        if (links is not null)
        {
            content.Children.Add(new TextBlock { Text = Texts.ProfileLinksHeader, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new(0, 4, 0, 0) });
            content.Children.Add(links.Panel);
        }
        dialog.Content = new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var wait = args.GetDeferral();
            try
            {
                dialog.IsPrimaryButtonEnabled = false;
                error.Visibility = Visibility.Collapsed;
                await Source.UpdateProfileAsync(new(name.Box.Text, description.Box.Text.Replace('\r', '\n'), pronouns.Box.Text, avatar, banner)
                {
                    Links = links?.Collect(),
                });
            }
            catch (Exception e)
            {
                error.Text = App.Describe(e);
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
                Check();
            }
            finally { wait.Complete(); }
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private static BitmapImage Show(ImageChange.Replace image, int width)
    {
        var bitmap = new BitmapImage { DecodePixelWidth = width };
        var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
        _ = Load();
        return bitmap;

        async Task Load()
        {
            await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(image.Data));
            stream.Seek(0);
            await bitmap.SetSourceAsync(stream);
        }
    }

    // "Ändern" öffnet die Dateiauswahl, "Entfernen" nimmt das Bild weg.
    private static StackPanel Choices(ContentDialog dialog, uint maxSize, Action<ImageChange.Replace> replaced, Action removed, TextBlock error)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var change = new Button { Content = Texts.ChangePicture };
        change.Click += async (_, _) =>
        {
            change.IsEnabled = false;
            try
            {
                var files = await ComposeView.PickAsync("profile-image", Windows.Storage.Pickers.PickerLocationId.PicturesLibrary, ImagePrep.Extensions, "--image", false);
                if (files is [var file, ..])
                {
                    var image = await ImagePrep.PrepareAsync(file, maxSize);
                    replaced(new ImageChange.Replace(image.Data, image.MimeType));
                    error.Visibility = Visibility.Collapsed;
                }
            }
            catch (Exception e)
            {
                error.Text = App.Describe(e);
                error.Visibility = Visibility.Visible;
            }
            finally { change.IsEnabled = true; }
        };
        var remove = new Button { Content = Texts.Remove };
        remove.Click += (_, _) => removed();
        row.Children.Add(change);
        row.Children.Add(remove);
        return row;
    }

    // Die Links untereinander: Titel, Adresse, nach oben, entfernen; darunter "Link hinzufügen".
    private sealed class LinkList
    {
        public StackPanel Panel { get; } = new() { Spacing = 8 };
        private readonly StackPanel rows = new() { Spacing = 8 };
        private readonly Button add = new() { Content = Texts.AddLink };
        private readonly List<(Grid Row, TextBox Title, TextBox Url, LinkEdit? Original)> items = [];

        public LinkList(IReadOnlyList<LinkEdit> links)
        {
            foreach (var link in links.Take(ProfileLinks.Max)) Add(link);
            add.Click += (_, _) => { Add(null); items[^1].Url.Focus(FocusState.Programmatic); };
            Panel.Children.Add(rows);
            Panel.Children.Add(add);
            Update();
        }

        private void Add(LinkEdit? link)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var title = new TextBox { Text = link?.Title ?? "", PlaceholderText = Texts.LinkTitle, MaxLength = ProfileLinks.MaxTitle };
            var url = new TextBox { Text = link?.Url ?? "", PlaceholderText = Texts.LinkAddress, InputScope = new() { Names = { new() { NameValue = Microsoft.UI.Xaml.Input.InputScopeNameValue.Url } } } };
            var up = IconButton("\uE70E", Texts.MoveUp);
            var remove = IconButton("\uE74D", Texts.Remove);
            Grid.SetColumn(url, 1);
            Grid.SetColumn(up, 2);
            Grid.SetColumn(remove, 3);
            row.Children.Add(title);
            row.Children.Add(url);
            row.Children.Add(up);
            row.Children.Add(remove);
            var item = (row, title, url, link);
            items.Add(item);
            rows.Children.Add(row);
            up.Click += (_, _) =>
            {
                var i = items.FindIndex(x => x.Row == row);
                if (i <= 0) return;
                (items[i - 1], items[i]) = (items[i], items[i - 1]);
                rows.Children.RemoveAt(i);
                rows.Children.Insert(i - 1, row);
                Update();
            };
            remove.Click += (_, _) =>
            {
                items.RemoveAll(x => x.Row == row);
                rows.Children.Remove(row);
                Update();
            };
            Update();
        }

        private static Button IconButton(string glyph, string name)
        {
            var button = new Button { Content = new FontIcon { Glyph = glyph, FontSize = 14 }, Padding = new(8), VerticalAlignment = VerticalAlignment.Stretch };
            ToolTipService.SetToolTip(button, name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
            return button;
        }

        private void Update()
        {
            add.IsEnabled = items.Count < ProfileLinks.Max;
            for (var i = 0; i < items.Count; i++) ((Button)items[i].Row.Children[2]).IsEnabled = i > 0;
        }

        /// <summary>Leere Zeilen fallen weg; eine ungültige Adresse meldet das Speichern.</summary>
        public IReadOnlyList<LinkEdit> Collect() =>
            [.. items.Where(x => x.Url.Text.Trim().Length > 0).Select(x =>
                (x.Original ?? new LinkEdit("", "")) with { Url = ProfileLinks.Normalize(x.Url.Text) ?? x.Url.Text.Trim(), Title = x.Title.Text.Trim() })];
    }

    private sealed class TextField
    {
        public required StackPanel Panel { get; init; }
        public required TextBox Box { get; init; }
        public bool Fits { get; set; } = true;
        public Action? Changed { get; set; }
    }

    private static TextField Field(string header, string text, int max, bool multiline)
    {
        var box = new TextBox
        {
            // AcceptsReturn muss vor dem Text gesetzt sein: ein einzeiliges Feld verwirft alles nach dem ersten Zeilenumbruch.
            Header = header, AcceptsReturn = multiline, Text = text, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap,
            MinHeight = multiline ? 110 : 0, MaxHeight = multiline ? 220 : double.PositiveInfinity,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        var count = new TextBlock
        {
            HorizontalAlignment = HorizontalAlignment.Right, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        };
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(box);
        panel.Children.Add(count);
        var field = new TextField { Panel = panel, Box = box };
        void Update()
        {
            var used = new StringInfo(box.Text.Replace("\r\n", "\n")).LengthInTextElements;
            field.Fits = used <= max;
            count.Text = field.Fits ? $"{used} / {max}" : Texts.TooLong(used, max);
            count.Foreground = (Brush)Application.Current.Resources[field.Fits ? "TextFillColorSecondaryBrush" : "SystemFillColorCriticalBrush"];
            field.Changed?.Invoke();
        }
        box.TextChanged += (_, _) => Update();
        Update();
        return field;
    }
}
