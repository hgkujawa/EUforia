using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed partial class TimelineView : Page
{
    private AppSettings? shownSettings;
    private string? shownDid;

    public TimelineView()
    {
        InitializeComponent();
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(Update);
        App.Store.SettingsChanged += Update;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) => Update();

    private void Update()
    {
        var did = Source.CurrentDid;
        Welcome.Visibility = did is null ? Visibility.Visible : Visibility.Collapsed;
        Posts.Visibility = RefreshButton.Visibility = did is null ? Visibility.Collapsed : Visibility.Visible;
        WelcomeText.Text = App.Account.PreviousHandle is null
            ? Texts.WelcomeText
            : Texts.WelcomeAgain;

        // Nur neu laden, wenn sich Konto oder Filter geändert haben, sonst bleibt die Leseposition erhalten.
        if (did != shownDid || !ReferenceEquals(shownSettings, App.Store.Settings)) Restart();
    }

    private void Restart()
    {
        shownDid = Source.CurrentDid;
        shownSettings = App.Store.Settings;
        Posts.Start(shownDid is null ? null : Source.TimelineAsync);
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => Restart();

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSettings();
}
