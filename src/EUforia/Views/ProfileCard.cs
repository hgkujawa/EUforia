using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Kurzinfo zu einem Konto, wenn die Maus über einer Erwähnung oder einem Profilbild steht.</summary>
public static class ProfileCard
{
    /// <param name="actor">DID oder Handle.</param>
    /// <param name="name">Steht da, bis die Karte geladen ist; ohne Namen dreht sich ein Ring.</param>
    public static void Attach(DependencyObject target, string actor, string? name = null)
    {
        var tip = new ToolTip { MaxWidth = 340, Content = name is null ? new ProgressRing { IsActive = true, Width = 20, Height = 20 } : name };
        var loaded = false;
        tip.Opened += async (_, _) =>
        {
            if (loaded) return;
            loaded = true;
            try { tip.Content = Build(await Source.ProfileAsync(actor, default)); }
            catch
            {
                tip.Content = new TextBlock { Text = Texts.ProfileUnavailable };
                loaded = false;
            }
        };
        ToolTipService.SetToolTip(target, tip);
    }

    private static StackPanel Build(Profile profile)
    {
        var head = new Grid { ColumnSpacing = 10 };
        head.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new());
        head.Children.Add(new PersonPicture
        {
            Width = 44, Height = 44, DisplayName = profile.Name,
            ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 88 },
        });
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var name = new TextBlock { Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], TextWrapping = TextWrapping.Wrap };
        name.ShowText(profile.Name);
        names.Children.Add(name);
        names.Children.Add(Secondary($"@{profile.Handle}"));
        Grid.SetColumn(names, 1);
        head.Children.Add(names);

        var card = new StackPanel { Spacing = 8, Padding = new(2, 4, 2, 4) };
        card.Children.Add(head);
        if (profile.Description.Length > 0)
        {
            var description = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 5, TextTrimming = TextTrimming.CharacterEllipsis };
            description.ShowText(profile.Description);
            card.Children.Add(description);
        }
        card.Children.Add(Secondary(Texts.ProfileCounts(profile.Followers, profile.Follows, profile.Posts)));
        return card;
    }

    private static TextBlock Secondary(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
