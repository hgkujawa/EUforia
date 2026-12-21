using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Erste Ebene der Einstellungen: Konto oben, darunter die Bereiche.</summary>
public sealed partial class SettingsView : Page
{
    private static readonly (string Title, string Glyph, Type View)[] Sections =
    [
        (Texts.Account, "\uE77B", typeof(AccountSettingsView)),
        (Texts.LanguagesTitle, "\uE774", typeof(LanguageSettingsView)),
        (Texts.Feeds, "\uE8FD", typeof(FeedSettingsView)),
        (Texts.About, "\uE946", typeof(AboutView)),
    ];

    public SettingsView()
    {
        InitializeComponent();
        foreach (var (title, glyph, view) in Sections) Entries.Children.Add(Entry(title, glyph, view));
        ShowProfile();
    }

    private Button Entry(string title, string glyph, Type view)
    {
        var content = new Grid { ColumnSpacing = 16 };
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        content.ColumnDefinitions.Add(new());
        content.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var text = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
        var chevron = new FontIcon { Glyph = "\uE76C", FontSize = 12 };
        Grid.SetColumn(text, 1);
        Grid.SetColumn(chevron, 2);
        content.Children.Add(new FontIcon { Glyph = glyph, FontSize = 20 });
        content.Children.Add(text);
        content.Children.Add(chevron);

        var button = new Button
        {
            Content = content,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new(0),
            MinHeight = 48,
            Padding = new(12, 0, 12, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(button, title);
        button.Click += (_, _) => Frame.Navigate(view);
        return button;
    }

    private async void ShowProfile()
    {
        var session = App.Account.Session;
        ProfilePanel.Visibility = SignOutPanel.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        if (session is null) return;
        Avatar.DisplayName = ProfileName.Text = session.Handle;
        ProfileHandle.Text = "@" + session.Handle;
        if (await App.TryGetProfileAsync() is not { } profile) return;
        Avatar.DisplayName = profile.Name;
        ProfileName.ShowText(profile.Name);
        if (profile.Avatar is not null) Avatar.ProfilePicture = new BitmapImage(profile.Avatar) { DecodePixelWidth = 160 };
    }

    private async void OnSignOut(object sender, RoutedEventArgs e)
    {
        var done = App.Account.SignOutAsync();
        ShowProfile();
        await done;
    }
}
