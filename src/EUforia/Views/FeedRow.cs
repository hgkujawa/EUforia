using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Zeile für einen Feed oder ein Startpaket: Bild, Name, Beschreibung und rechts ein Knopf.</summary>
internal static class FeedRow
{
    public static Grid Create(FeedInfo info, Action pinChanged) =>
        Create(info.Feed.Name, info.Feed.Avatar, Texts.FeedBy(info.CreatorHandle), info.Description, PinButton(info.Feed, pinChanged), () => App.ShowFeed(info));

    public static Grid Create(StarterPack pack) =>
        Create(pack.Name, null, Texts.FeedBy(pack.CreatorHandle), pack.Description, null, () => App.ShowStarterPack(pack), "\uE716");

    public static Button PinButton(PinnedFeed feed, Action changed)
    {
        var button = new Button { VerticalAlignment = VerticalAlignment.Top };
        void Show()
        {
            var pinned = IsPinned(feed);
            button.Content = pinned ? Texts.Unpin : Texts.Pin;
            AutomationProperties.SetName(button, pinned ? Texts.UnpinFeed(feed.Name) : Texts.PinFeed(feed.Name));
        }
        Show();
        button.Click += (_, _) =>
        {
            var pinned = IsPinned(feed);
            var others = App.Store.Settings.Feeds.Where(f => f.Uri != feed.Uri);
            App.Store.SaveSettings(App.Store.Settings with { Feeds = pinned ? [.. others] : [.. others, feed] });
            Show();
            changed();
        };
        return button;
    }

    private static bool IsPinned(PinnedFeed feed) => App.Store.Settings.Feeds.Any(f => f.Uri == feed.Uri);

    /// <param name="open">Mit dieser Aktion wird der Name zum Link.</param>
    public static Grid Create(string name, Uri? avatar, string subtitle, string description, Button? button, Action? open = null, string glyph = "\uE8FD")
    {
        var secondary = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
        var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap };
        title.ShowText(name);
        if (open is null) texts.Children.Add(title);
        else
        {
            var link = new HyperlinkButton { Content = title, Padding = new(0) };
            AutomationProperties.SetName(link, name);
            link.Click += (_, _) => open();
            texts.Children.Add(link);
        }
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
                ? new FontIcon { Glyph = glyph, FontSize = 18 }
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
