using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Feeds der Startseite: angeheftete lösen, neue suchen und anheften.</summary>
public sealed partial class FeedSettingsView : Page
{
    private IReadOnlyList<FeedInfo> found = [];
    private CancellationTokenSource loading = new();

    public FeedSettingsView()
    {
        InitializeComponent();
        Discover.Visibility = Source.CurrentDid is null ? Visibility.Collapsed : Visibility.Visible;
        ShowPinned();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await FindAsync("");

    protected override void OnNavigatedFrom(NavigationEventArgs e) => loading.Cancel();

    private async void OnSearch(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => await FindAsync(args.QueryText.Trim());

    private async Task FindAsync(string query)
    {
        if (Source.CurrentDid is null) return;
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        found = [];
        ShowFound();
        ErrorBar.IsOpen = false;
        Empty.Visibility = Visibility.Collapsed;
        Progress.Visibility = Visibility.Visible;
        try
        {
            var result = await Source.FindFeedsAsync(query, ct);
            if (ct.IsCancellationRequested) return;
            found = result;
            ShowFound();
            Empty.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception) when (ct.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
        }
        Progress.Visibility = Visibility.Collapsed;
    }

    private void ShowPinned()
    {
        Pinned.Children.Clear();
        Pinned.Children.Add(FeedRow.Create(Texts.Following, null, Texts.FollowingInfo, "", null));
        foreach (var feed in App.Store.Settings.Feeds) Pinned.Children.Add(FeedRow.Create(feed.Name, feed.Avatar, "", "", FeedRow.PinButton(feed, PinChanged)));
    }

    private void ShowFound()
    {
        Found.Children.Clear();
        foreach (var info in found)
            Found.Children.Add(FeedRow.Create(info, PinChanged));
    }

    private void PinChanged()
    {
        ShowPinned();
        ShowFound();
    }
}
