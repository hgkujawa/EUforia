using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Benachrichtigungen von Windows und was beim Schließen des Fensters geschieht.</summary>
public sealed partial class NotificationSettingsView : Page
{
    public NotificationSettingsView()
    {
        InitializeComponent();
        Add(Texts.AlertPosts, Texts.AlertPostsHint, App.Store.Settings.NotifyPosts, on => App.Store.Settings with { NotifyPosts = on });
        Add(Texts.AlertChats, Texts.AlertChatsHint, App.Store.Settings.NotifyChats, on => App.Store.Settings with { NotifyChats = on });
        Add(Texts.CloseToTray, Texts.CloseToTrayHint, App.Store.Settings.CloseToTray, on => App.Store.Settings with { CloseToTray = on });
    }

    private void Add(string title, string hint, bool value, Func<bool, AppSettings> change)
    {
        var toggle = new ToggleSwitch { Header = title, IsOn = value, OnContent = Texts.On, OffContent = Texts.Off, Margin = new(12, 12, 12, 0) };
        toggle.Toggled += (_, _) => App.Store.SaveSettings(change(toggle.IsOn));
        Entries.Children.Add(toggle);
        Entries.Children.Add(new TextBlock
        {
            Text = hint, TextWrapping = TextWrapping.Wrap, Margin = new(12, 0, 12, 12),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
    }
}
