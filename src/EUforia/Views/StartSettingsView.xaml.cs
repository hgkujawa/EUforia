using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Start mit Windows und was beim Schließen des Fensters geschieht.</summary>
public sealed partial class StartSettingsView : Page
{
    private readonly ToggleSwitch autostart = Toggle(Texts.Autostart);
    private readonly Button openWindows = new() { Content = Texts.OpenStartupApps, Margin = new(12, 0, 12, 12), Visibility = Visibility.Collapsed };
    private readonly TextBlock autostartHint = Hint(Texts.AutostartHint);
    private bool showing;

    public StartSettingsView()
    {
        InitializeComponent();
        autostart.IsEnabled = false;
        autostart.Toggled += async (_, _) => { if (!showing) await ShowAsync(() => Autostart.SetAsync(autostart.IsOn)); };
        openWindows.Click += async (_, _) => await Windows.System.Launcher.LaunchUriAsync(new("ms-settings:startupapps"));
        Entries.Children.Add(autostart);
        Entries.Children.Add(autostartHint);
        Entries.Children.Add(openWindows);

        var tray = Toggle(Texts.CloseToTray);
        tray.IsOn = App.Store.Settings.CloseToTray;
        tray.Toggled += (_, _) => App.Store.SaveSettings(App.Store.Settings with { CloseToTray = tray.IsOn });
        Entries.Children.Add(tray);
        Entries.Children.Add(Hint(Texts.CloseToTrayHint));

        Loaded += async (_, _) => await ShowAsync(Autostart.GetAsync);
        // Wer gerade in den Einstellungen von Windows war, sieht hier gleich den neuen Stand.
        GotFocus += async (_, _) => { if (openWindows.Visibility == Visibility.Visible) await ShowAsync(Autostart.GetAsync); };
    }

    private async Task ShowAsync(Func<Task<AutostartState>> ask)
    {
        if (showing) return;
        showing = true;
        try
        {
            var state = await ask();
            autostart.IsOn = state == AutostartState.On;
            autostart.IsEnabled = state != AutostartState.Blocked;
            autostartHint.Text = state == AutostartState.Blocked ? Texts.AutostartBlocked : Texts.AutostartHint;
            openWindows.Visibility = state == AutostartState.Blocked ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception e) { App.ShowError(e); }
        finally { showing = false; }
    }

    private static ToggleSwitch Toggle(string title) => new() { Header = title, OnContent = Texts.On, OffContent = Texts.Off, Margin = new(12, 12, 12, 0) };

    private static TextBlock Hint(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Margin = new(12, 0, 12, 12),
        Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
