using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Sprachauswahl, in der rechten Spalte und in den Einstellungen.</summary>
public sealed partial class LanguageFilterView : UserControl
{
    private readonly List<CheckBox> boxes = [];
    private readonly ToggleSwitch unlabelled = new()
    {
        Header = Texts.PostsWithoutLanguage, OnContent = Texts.Show, OffContent = Texts.Hide, Margin = new(0, 8, 0, 0),
    };
    private bool updating;

    public LanguageFilterView()
    {
        var panel = new StackPanel();
        foreach (var language in PostLanguages.Available)
        {
            var box = new CheckBox { Content = language.Name, Tag = language.Code };
            box.Click += Save;
            boxes.Add(box);
            panel.Children.Add(box);
        }
        unlabelled.Toggled += Save;
        panel.Children.Add(unlabelled);
        Content = panel;
        ShowSettings();
        Loaded += (_, _) => { App.Store.SettingsChanged += ShowSettings; ShowSettings(); };
        Unloaded += (_, _) => App.Store.SettingsChanged -= ShowSettings;
    }

    private void ShowSettings()
    {
        updating = true;
        foreach (var box in boxes) box.IsChecked = App.Store.Settings.Languages.Contains((string)box.Tag);
        unlabelled.IsOn = App.Store.Settings.ShowPostsWithoutLanguage;
        updating = false;
    }

    private void Save(object sender, RoutedEventArgs e)
    {
        if (updating) return;
        App.Store.SaveSettings(App.Store.Settings with
        {
            Languages = [.. boxes.Where(b => b.IsChecked == true).Select(b => (string)b.Tag)],
            ShowPostsWithoutLanguage = unlabelled.IsOn,
        });
    }
}
