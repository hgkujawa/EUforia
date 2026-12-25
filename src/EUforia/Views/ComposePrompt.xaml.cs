using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Sieht aus wie ein Eingabefeld und öffnet die Seite für einen neuen Beitrag. Steht über den Beiträgen der Startseite und rollt mit.</summary>
public sealed partial class ComposePrompt : UserControl
{
    public ComposePrompt()
    {
        InitializeComponent();
        // Erst jetzt gibt es das Fenster sicher. Die Ansicht kann mehrmals geladen werden, danach kann das Profil ein anderes Bild haben.
        Loaded += (_, _) =>
        {
            if (!Area.AllowDrop) App.ComposeFromDrops(Area);
            ShowAvatar();
        };
    }

    private async void ShowAvatar()
    {
        if (await App.TryGetProfileAsync() is not { } profile) return;
        Avatar.DisplayName = profile.Name;
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 80 };
    }

    private void OnCompose(object sender, RoutedEventArgs e) => App.ShowCompose();

    private void OnComposeWithImages(object sender, RoutedEventArgs e) => App.ShowCompose(pickImages: true);
}
