using EUforia.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;

namespace EUforia;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "EUforia.ico"));
        AppWindow.Resize(new SizeInt32(900, 1100));
        Navigation.SelectedItem = TimelineItem;
    }

    public void ShowSettings() => Navigation.SelectedItem = SettingsItem;

    private void OnSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) =>
        ContentFrame.Navigate(ReferenceEquals(args.SelectedItem, SettingsItem) ? typeof(SettingsView) : typeof(TimelineView),
            null, new EntranceNavigationTransitionInfo());
}
