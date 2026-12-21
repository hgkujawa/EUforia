using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Links zu Datenschutz und Bedingungen, in der rechten Spalte und unter "O aplikacji".</summary>
public sealed partial class LegalLinks : UserControl
{
    public LegalLinks()
    {
        var text = new TextBlock
        {
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        };
        text.Inlines.Add(Link(Texts.Privacy, "https://rentenbaer.de/euforia-datenschutz.html"));
        text.Inlines.Add(new Run { Text = " · " });
        text.Inlines.Add(Link(Texts.Terms, "https://rentenbaer.de/euforia-bedingungen.html"));
        Content = text;
    }

    private static Hyperlink Link(string title, string address)
    {
        var link = new Hyperlink
        {
            UnderlineStyle = UnderlineStyle.None,
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        };
        link.Inlines.Add(new Run { Text = title });
        link.Click += async (_, _) => await App.OpenAsync(new(address));
        return link;
    }
}
