using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace EUforia.Views;

/// <summary>Design und Akzentfarbe. Sie gelten nach einem Neustart der App.</summary>
public sealed partial class AppearanceView : Page
{
    // Was beim Start galt, um zu erkennen, ob ein Neustart nötig ist.
    private static readonly (string?, string?, string) Started = (App.Store.Settings.Theme, App.Store.Settings.Accent, App.Store.Settings.UiLanguage);

    public AppearanceView()
    {
        InitializeComponent();
        _ = Started;
        var settings = App.Store.Settings;
        foreach (var (language, languageName) in Texts.UiLanguages)
        {
            var button = new RadioButton { Content = languageName, GroupName = "language", IsChecked = settings.UiLanguage == language };
            button.Checked += (_, _) => Save(App.Store.Settings with { UiLanguage = language });
            UiLanguages.Children.Add(button);
        }
        foreach (var (code, name) in new[] { ((string?)null, Texts.LikeWindows), ("light", Texts.ThemeLight), ("dark", Texts.ThemeDark), (Appearance.Black, Texts.ThemeBlack) })
        {
            var button = new RadioButton { Content = name, GroupName = "theme", IsChecked = settings.Theme == code };
            button.Checked += (_, _) => Save(App.Store.Settings with { Theme = code });
            Themes.Children.Add(button);
        }
        foreach (var (dates, name) in new[] { (false, Texts.AgeRelative), (true, Texts.AgeDate) })
        {
            var button = new RadioButton { Content = name, GroupName = "age", IsChecked = settings.ShowDates == dates };
            button.Checked += (_, _) => Save(App.Store.Settings with { ShowDates = dates });
            Ages.Children.Add(button);
        }

        Accents.Children.Add(AccentButton(null, Texts.LikeWindows, new SolidColorBrush(new Windows.UI.ViewManagement.UISettings()
            .GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent))));
        foreach (var accent in Appearance.Accents)
            Accents.Children.Add(AccentButton(accent.Hex, accent.Name, new SolidColorBrush(Appearance.Parse(accent.Hex)!.Value)));
        ShowRestart();
    }

    private RadioButton AccentButton(string? hex, string name, Brush color)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        content.Children.Add(new Ellipse { Width = 20, Height = 20, Fill = color, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
        var button = new RadioButton { Content = content, GroupName = "accent", IsChecked = App.Store.Settings.Accent == hex };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        button.Checked += (_, _) => Save(App.Store.Settings with { Accent = hex });
        return button;
    }

    private void Save(AppSettings settings)
    {
        App.Store.SaveSettings(settings);
        ShowRestart();
    }

    private void ShowRestart() => RestartBar.IsOpen = (App.Store.Settings.Theme, App.Store.Settings.Accent, App.Store.Settings.UiLanguage) != Started;

    private void OnRestart(object sender, RoutedEventArgs e) => App.Restart();
}
