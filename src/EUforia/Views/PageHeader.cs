using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace EUforia.Views;

/// <summary>Kopfzeile einer Seite, auf Unterseiten mit Zurück-Knopf.</summary>
public sealed partial class PageHeader : UserControl
{
    private readonly TextBlock title = new()
    {
        Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], VerticalAlignment = VerticalAlignment.Center,
    };
    private readonly Button back = new()
    {
        Content = new FontIcon { Glyph = "\uE72B", FontSize = 16 }, Visibility = Visibility.Collapsed,
    };

    public PageHeader()
    {
        AutomationProperties.SetName(back, Texts.Back);
        ToolTipService.SetToolTip(back, Texts.BackHint);
        back.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = VirtualKey.Left, Modifiers = VirtualKeyModifiers.Menu });
        back.Click += (_, _) => App.GoBack();

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 12, MinHeight = 56, Padding = new(16, 12, 16, 12),
            BorderThickness = new(0, 0, 0, 1), BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
        };
        panel.Children.Add(back);
        panel.Children.Add(title);
        Content = panel;
    }

    public string Title { get => title.Text; set => title.Text = value; }

    public bool CanGoBack
    {
        get => back.Visibility == Visibility.Visible;
        set => back.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
    }
}
