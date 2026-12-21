using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Profil mit Beiträgen: aus dem Menü das eigene, mit einer DID als Parameter das eines anderen Kontos.</summary>
public sealed partial class ProfileView : Page
{
    private bool fromMenu;

    public ProfileView() => InitializeComponent();

    public string? Did { get; private set; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        fromMenu = e.Parameter is not string;
        Header.CanGoBack = !fromMenu;
        Did = e.Parameter as string ?? Source.CurrentDid;
        App.Account.Changed += OnAccountChanged;
        Load();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        App.Account.Changed -= OnAccountChanged;
        Posts.Start(null);
    }

    private void OnAccountChanged() => DispatcherQueue.TryEnqueue(() =>
    {
        if (!fromMenu || Did == Source.CurrentDid) return;
        Did = Source.CurrentDid;
        Load();
    });

    private void Load()
    {
        SignedOut.Visibility = Did is null ? Visibility.Visible : Visibility.Collapsed;
        Posts.Visibility = Did is null ? Visibility.Collapsed : Visibility.Visible;
        Details.Visibility = Visibility.Collapsed;
        if (Did is not { } did) { Posts.Start(null); return; }

        // Das Profil gehört zum ersten Laden, so gibt es bei Fehlern nur eine Meldung und "Mehr laden" versucht beides erneut.
        var loaded = false;
        Posts.Start(async (cursor, ct) =>
        {
            if (!loaded)
            {
                var profile = await Source.ProfileAsync(did, ct);
                ct.ThrowIfCancellationRequested();
                Show(profile);
                loaded = true;
            }
            return await Source.AuthorPostsAsync(did, cursor, ct);
            // Die eigenen Beiträge sieht man immer alle, bei anderen gilt der Sprachfilter.
        }, filter: did != Source.CurrentDid);
    }

    private void Show(Profile profile)
    {
        Banner.Source = profile.Banner is null ? null : new BitmapImage(profile.Banner);
        Avatar.DisplayName = DisplayName.Text = profile.Name;
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 176 };
        Handle.Text = "@" + profile.Handle;
        Description.Text = profile.Description;
        Description.Visibility = profile.Description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Counts.Text = Texts.ProfileCounts(profile.Followers, profile.Follows, profile.Posts);
        Details.Visibility = Visibility.Visible;
    }

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSignIn();
}
