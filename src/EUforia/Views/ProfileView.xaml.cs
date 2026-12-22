using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Profil mit Beiträgen: aus dem Menü das eigene, mit einer DID als Parameter das eines anderen Kontos.</summary>
public sealed partial class ProfileView : Page
{
    public ProfileView() => InitializeComponent();

    /// <summary>Das eigene Profil als Menüseite, nicht über einen Beitrag geöffnet.</summary>
    public bool FromMenu { get; private set; }

    public string? Did { get; private set; }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        FromMenu = e.Parameter is not string;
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
        if (!FromMenu || Did == Source.CurrentDid) return;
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
        Avatar.DisplayName = profile.Name;
        DisplayName.ShowText(profile.Name);
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 176 };
        Handle.Text = "@" + profile.Handle + (profile.Pronouns.Length > 0 ? " · " + profile.Pronouns : "");
        Description.Blocks.Clear();
        var paragraph = new Microsoft.UI.Xaml.Documents.Paragraph();
        RichText.Fill(paragraph.Inlines, Facets.Split(profile.Description));
        Description.Blocks.Add(paragraph);
        RichText.UnderlineOnHover(Description);
        Description.Visibility = profile.Description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        ShowLinks(profile.Links);
        Counts.Text = Texts.ProfileCounts(profile.Followers, profile.Follows, profile.Posts);
        shownProfile = profile;
        BellButton.Visibility = profile.Did.Length > 0 && profile.Did != Source.CurrentDid && Source.CurrentDid is not null && (profile.CanSubscribe || Source.Demo)
            ? Visibility.Visible : Visibility.Collapsed;
        ShowBell(profile.Subscription);
        Details.Visibility = Visibility.Visible;
    }

    private Profile? shownProfile;

    private void ShowBell(ActivitySubscription subscription)
    {
        NotifyOff.IsChecked = subscription == ActivitySubscription.None;
        NotifyPosts.IsChecked = subscription == ActivitySubscription.Posts;
        NotifyAll.IsChecked = subscription == ActivitySubscription.PostsAndReplies;
        var on = subscription != ActivitySubscription.None;
        BellIcon.Foreground = on ? (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"] : null;
        if (!on) BellIcon.ClearValue(FontIcon.ForegroundProperty);
        var hint = on ? Texts.NotifyOn : Texts.NotifyMe;
        ToolTipService.SetToolTip(BellButton, hint);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BellButton, hint);
    }

    private async void OnNotify(object sender, RoutedEventArgs e)
    {
        if (shownProfile is not { } profile) return;
        var wanted = sender == NotifyAll ? ActivitySubscription.PostsAndReplies : sender == NotifyPosts ? ActivitySubscription.Posts : ActivitySubscription.None;
        if (wanted == profile.Subscription) return;
        ShowBell(wanted);
        try
        {
            await Source.SubscribeAsync(profile.Did, wanted);
            shownProfile = profile with { Subscription = wanted };
        }
        catch (Exception ex)
        {
            ShowBell(profile.Subscription);
            App.ShowError(ex);
        }
    }

    private void ShowLinks(IReadOnlyList<ProfileLink> links)
    {
        Links.Blocks.Clear();
        Links.Visibility = links.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var paragraph = new Paragraph();
        foreach (var link in links)
        {
            if (paragraph.Inlines.Count > 0) paragraph.Inlines.Add(new Run { Text = "    " });
            if (link.Icon is not null)
            {
                var icon = new Image { Source = new BitmapImage(link.Icon) { DecodePixelWidth = 32 }, Width = 16, Height = 16, Margin = new(0, 0, 6, -3) };
                paragraph.Inlines.Add(new InlineUIContainer { Child = icon });
            }
            var hyperlink = new Hyperlink { UnderlineStyle = UnderlineStyle.None };
            // Geschützte Leerzeichen, damit ein Titel nicht umbrochen wird.
            hyperlink.Inlines.AddText(link.Title.Replace(' ', '\u00A0'));
            hyperlink.Click += async (_, _) => await App.OpenAsync(link.Uri);
            // Den Titel wählt der Inhaber frei, deshalb zeigt der Hinweis die echte Adresse.
            ToolTipService.SetToolTip(hyperlink, link.Uri.ToString());
            paragraph.Inlines.Add(hyperlink);
        }
        Links.Blocks.Add(paragraph);
    }

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSignIn();
}
