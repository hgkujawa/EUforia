using System.Collections.ObjectModel;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed partial class TimelineView : Page
{
    private readonly ObservableCollection<Post> posts = [];
    private FilteredTimeline? timeline;
    private AppSettings? shownSettings;
    private string? shownDid;
    private CancellationTokenSource loading = new();

    public TimelineView()
    {
        InitializeComponent();
        PostList.ItemsSource = posts;
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(Update);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) => Update();

    private void Update()
    {
        var did = CurrentDid;
        Welcome.Visibility = did is null ? Visibility.Visible : Visibility.Collapsed;
        PostList.Visibility = RefreshButton.Visibility = did is null ? Visibility.Collapsed : Visibility.Visible;
        FilterInfo.Text = "Sprachen: " + string.Join(", ",
            PostLanguages.Available.Where(l => App.Store.Settings.Languages.Contains(l.Code)).Select(l => l.Name).DefaultIfEmpty("keine"));

        // Nur neu laden, wenn sich Konto oder Filter geändert haben, sonst bleibt die Leseposition erhalten.
        if (did != shownDid || !ReferenceEquals(shownSettings, App.Store.Settings)) Restart();
    }

    private async void Restart()
    {
        loading.Cancel();
        loading = new();
        posts.Clear();
        shownDid = CurrentDid;
        shownSettings = App.Store.Settings;
        timeline = shownDid is null ? null : new(LoadPageAsync, shownSettings);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (timeline is not { } current) return;
        var ct = loading.Token;
        ErrorBar.IsOpen = false;
        MoreButton.Visibility = Visibility.Collapsed;
        FooterText.Text = "";
        Progress.IsActive = true;
        try
        {
            var next = await current.NextAsync(ct);
            if (ct.IsCancellationRequested) return;
            foreach (var post in next) posts.Add(post);
            FooterText.Text = (current.AtEnd ? "Das war alles." : posts.Count == 0 ? "Noch keine passenden Beiträge gefunden." : "")
                + (current.Hidden > 0 ? $" {current.Hidden} Beiträge in anderen Sprachen ausgeblendet." : "");
        }
        catch (Exception) when (ct.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
        }
        Progress.IsActive = false;
        MoreButton.Visibility = current.AtEnd ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => Restart();

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync();

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSettings();

#if DEBUG
    // "EUforia.exe --demo" zeigt einen öffentlichen Feed, um die Oberfläche ohne Konto zu prüfen.
    private static readonly bool Demo = Environment.GetCommandLineArgs().Contains("--demo");

    private static string? CurrentDid => Demo ? "demo" : App.Account.Session?.Did;

    private static async Task<TimelinePage> LoadPageAsync(string? cursor, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetTimelineAsync(cursor, ct);
        using var http = new HttpClient { DefaultRequestHeaders = { { "Accept-Language", "de,pl" } } };
        using var json = System.Text.Json.JsonDocument.Parse(await http.GetStringAsync(
            "https://public.api.bsky.app/xrpc/app.bsky.feed.getFeed?limit=50&feed=at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.generator/whats-hot"
            + (cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}"), ct));
        return FeedParser.Parse(json.RootElement);
    }
#else
    private static string? CurrentDid => App.Account.Session?.Did;

    private static Task<TimelinePage> LoadPageAsync(string? cursor, CancellationToken ct) => App.Account.GetTimelineAsync(cursor, ct);
#endif
}
