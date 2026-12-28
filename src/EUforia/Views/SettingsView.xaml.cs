using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Erste Ebene der Einstellungen: Konto oben, darunter die Bereiche.</summary>
public sealed partial class SettingsView : Page
{
    private static readonly (string Title, string Glyph, Type View)[] Sections =
    [
        (Texts.Account, "\uE77B", typeof(AccountSettingsView)),
        (Texts.Notifications, "\uEA8F", typeof(NotificationSettingsView)),
        (Texts.StartAndClose, "\uE7E8", typeof(StartSettingsView)),
        (Texts.LanguagesTitle, "\uE774", typeof(LanguageSettingsView)),
        (Texts.MediaAndContent, "\uE8B9", typeof(MediaSettingsView)),
        (Texts.Comments, "\uE8BD", typeof(CommentSettingsView)),
        (Texts.Interactions, "\uE8F2", typeof(InteractionSettingsView)),
        (Texts.Moderation, "\uE83D", typeof(ModerationView)),
        (Texts.Appearance, "\uE790", typeof(AppearanceView)),
        (Texts.RightColumn, "\uE90D", typeof(ColumnSettingsView)),
        (Texts.Feedback, "\uED15", typeof(AboutView)),
        (Texts.About, "\uE946", typeof(AboutView)),
    ];

    public SettingsView()
    {
        InitializeComponent();
        foreach (var (title, glyph, view) in Sections) Entries.Children.Add(SettingsEntry.Create(this, title, glyph, view));
        ShowProfile();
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
        var done = App.SignOutAsync();
        ShowProfile();
        await done;
    }
}
