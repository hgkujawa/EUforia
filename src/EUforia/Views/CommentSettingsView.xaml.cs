using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Kommentare als Baum oder als Liste nach Zeit.</summary>
public sealed partial class CommentSettingsView : Page
{
    public CommentSettingsView()
    {
        InitializeComponent();
        (App.Store.Settings.CommentTree ? Tree : List).IsChecked = true;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(Tree, EUforia.Core.Texts.CommentTree);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(List, EUforia.Core.Texts.CommentList);
    }

    private void OnTree(object sender, RoutedEventArgs e) => Save(true);

    private void OnList(object sender, RoutedEventArgs e) => Save(false);

    private static void Save(bool tree)
    {
        if (App.Store.Settings.CommentTree != tree) App.Store.SaveSettings(App.Store.Settings with { CommentTree = tree });
    }
}
