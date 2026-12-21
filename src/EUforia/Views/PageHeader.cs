using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Kopfzeile einer Seite mit Zurück-Knopf.</summary>
public sealed partial class PageHeader : UserControl
{
    private readonly TextBlock title = new()
    {
        Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center,
    };

    public PageHeader()
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, MinHeight = 56, Padding = new(16, 12, 16, 12),
            BorderThickness = new(0, 0, 0, 1), BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
        };
        panel.Children.Add(new BackButton());
        panel.Children.Add(title);
        Content = panel;
    }

    public string Title { get => title.Text; set => title.Text = value; }
}
