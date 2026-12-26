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
        Entries.Children.Add(Hint(Texts.AutoplayHint));
        var bar = new Slider
        {
            Header = Texts.VideoBarTransparency(App.Store.Settings.VideoBarTransparency), Minimum = 0, Maximum = 80, StepFrequency = 10, SmallChange = 10, LargeChange = 20,
            Value = App.Store.Settings.VideoBarTransparency, IsThumbToolTipEnabled = false, Width = 320, HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left, Margin = new(12, 12, 12, 0),
        };
        bar.ValueChanged += (_, e) =>
        {
            var percent = (int)e.NewValue;
            bar.Header = Texts.VideoBarTransparency(percent);
            App.Store.SaveSettings(App.Store.Settings with { VideoBarTransparency = percent });
        };
        Entries.Children.Add(bar);
        Entries.Children.Add(Hint(Texts.VideoBarHint));
        var topics = new ToggleSwitch { Header = Texts.ShowTopics, IsOn = App.Store.Settings.ShowTopics, OnContent = Texts.On, OffContent = Texts.Off, Margin = new(12, 12, 12, 0) };
        topics.Toggled += (_, _) => App.Store.SaveSettings(App.Store.Settings with { ShowTopics = topics.IsOn });
        Entries.Children.Add(topics);
        Entries.Children.Add(Hint(Texts.ShowTopicsHint));
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text, TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap, Margin = new(12, 0, 12, 12),
        Style = (Microsoft.UI.Xaml.Style)Microsoft.UI.Xaml.Application.Current.Resources["CaptionTextBlockStyle"],
        Foreground = (Microsoft.UI.Xaml.Media.Brush)Microsoft.UI.Xaml.Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
