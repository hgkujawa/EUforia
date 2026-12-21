using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Zeile in den Einstellungen, die zu einer weiteren Seite führt.</summary>
public static class SettingsEntry
{
    public static Button Create(Page page, string title, string glyph, Type view)
    {
        var content = new Grid { ColumnSpacing = 16 };
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new());
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
        var chevron = new FontIcon { Glyph = "\uE76C", FontSize = 12 };
        Grid.SetColumn(text, 1);
        Grid.SetColumn(chevron, 2);
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 20 });
        content.Children.Add(text);
        content.Children.Add(chevron);

        var button = new Button
        {
            Content = content,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new(0),
            MinHeight = 48,
            Padding = new(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => page.Frame.Navigate(view);
        return button;
    }
}
