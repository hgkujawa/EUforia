using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace EUforia.Views;

/// <summary>Führt zur vorigen Seite. Nur sichtbar, wenn es eine gibt.</summary>
public sealed partial class BackButton : Button
{
    public BackButton()
    {
        Content = new FontIcon { Glyph = "\uE72B", FontSize = 16 };
        AutomationProperties.SetName(this, Texts.Back);
        ToolTipService.SetToolTip(this, Texts.BackHint);
        KeyboardAccelerators.Add(new KeyboardAccelerator { Key = VirtualKey.Left, Modifiers = VirtualKeyModifiers.Menu });
        Click += (_, _) => App.GoBack();
        Loaded += (_, _) => Visibility = App.CanGoBack ? Visibility.Visible : Visibility.Collapsed;
    }
}
