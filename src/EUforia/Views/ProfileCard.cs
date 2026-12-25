using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Kurzinfo zu einem Konto, wenn die Maus über einer Erwähnung oder einem Profilbild steht.</summary>
public static class ProfileCard
{
    /// <summary>
    /// Für ein Profilbild: Bild und Name sind schon bekannt und stehen sofort in der Karte, der Rest wird geladen, während Windows
    /// noch auf das Verweilen der Maus wartet. Einmal je Element aufrufen; who nennt das Konto, das es gerade zeigt.
    /// </summary>
    public static void Attach(FrameworkElement target, Func<Actor?> who)
    {
        var tip = new ToolTip { MaxWidth = 340 };
        string? shown = null;
        var over = false;
        async void Prepare()
        {
            if (who() is not { } actor || shown == actor.Did) return;
            shown = actor.Did;
            tip.Content = Build(new(actor.Name, actor.Handle, actor.Avatar), complete: false);
            // Wer nur über das Bild hinwegfährt, löst keine Anfrage aus.
            await Task.Delay(120);
            if (!over && !tip.IsOpen) { if (shown == actor.Did) shown = null; return; }
            try
            {
                var profile = await Source.ProfileAsync(actor.Did, default);
                if (shown == actor.Did) tip.Content = Build(profile);
            }
            catch (Exception) { if (shown == actor.Did) shown = null; }
        }
        target.PointerEntered += (_, _) => { over = true; Prepare(); };
        target.PointerExited += (_, _) => over = false;
        target.GotFocus += (_, _) => Prepare();
        tip.Opened += (_, _) => Prepare();
        ToolTipService.SetToolTip(target, tip);
    }

    /// <summary>Für eine Erwähnung im Text.</summary>
    /// <param name="actor">DID oder Handle.</param>
    public static void Attach(Hyperlink target, string actor)
    {
        var tip = new ToolTip { MaxWidth = 340, Content = new ProgressRing { IsActive = true, Width = 20, Height = 20 } };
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

    private static StackPanel Build(Profile profile, bool complete = true)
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

        var card = new StackPanel { Spacing = 8, MinWidth = 240, Padding = new(2, 4, 2, 4) };
        card.Children.Add(head);
        if (profile.Description.Length > 0)
        {
            var description = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 5, TextTrimming = TextTrimming.CharacterEllipsis };
            description.ShowText(profile.Description);
            card.Children.Add(description);
        }
        // Bis die Zahlen da sind, hält eine leere Zeile ihren Platz.
        card.Children.Add(Secondary(complete ? Texts.ProfileCounts(profile.Followers, profile.Follows, profile.Posts) : " "));
        return card;
    }

    private static TextBlock Secondary(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap,
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
