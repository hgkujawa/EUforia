using EUforia.Core;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

public sealed partial class MediaSettingsView : Page
{
    public MediaSettingsView()
    {
        InitializeComponent();
        Entries.Children.Add(SettingsEntry.Create(this, Texts.ExternalMedia, "\uE768", typeof(ExternalMediaView)));
        var autoplay = new ToggleSwitch { Header = Texts.AutoplayVideos, IsOn = App.Store.Settings.AutoplayVideos, OnContent = Texts.On, OffContent = Texts.Off, Margin = new(12, 12, 12, 0) };
        autoplay.Toggled += (_, _) => App.Store.SaveSettings(App.Store.Settings with { AutoplayVideos = autoplay.IsOn });
        Entries.Children.Add(autoplay);
        Entries.Children.Add(new TextBlock
        {
            Text = Texts.AutoplayHint, TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap, Margin = new(12, 0, 12, 12),
            Style = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
    }
}
