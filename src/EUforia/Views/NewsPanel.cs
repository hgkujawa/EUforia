using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Rechte Spalte: ein paar Schlagzeilen in den Sprachen, die für die Timeline gewählt sind.</summary>
public sealed partial class NewsPanel : UserControl
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer timer;
    private CancellationTokenSource loading = new();
    private IReadOnlyList<Post> posts = [];
    private string outlets = "";

    public NewsPanel()
    {
        Visibility = Visibility.Collapsed;
        timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = Interval;
        timer.Tick += async (_, _) => await LoadAsync();
        Loaded += async (_, _) =>
        {
            timer.Start();
            await LoadAsync();
        };
        App.Account.Changed += () => DispatcherQueue.TryEnqueue(async () => await LoadAsync());
        App.Store.SettingsChanged += () => DispatcherQueue.TryEnqueue(async () =>
        {
            if (outlets == Wanted) Show();
            else await LoadAsync();
        });
    }

    private static string Wanted => !App.Store.Settings.ShowNews ? "" : string.Join(";", News.ForColumn(App.Store.Settings).Select(g => string.Join(",", g)));

    private async Task LoadAsync()
    {
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        outlets = Wanted;
        if (!App.Store.Settings.ShowNews || (App.Account.Session is null && !Source.Demo))
        {
            posts = [];
            Show();
            return;
        }
        try
        {
            // Die Startseite hat Vorrang.
            if (posts.Count == 0) await Task.Delay(1000, ct);
            var pages = await Task.WhenAll(News.ForColumn(App.Store.Settings).SelectMany(o => o).Select(o => LoadAsync(o, ct)));
            if (ct.IsCancellationRequested) return;
            var loaded = pages.SelectMany(p => p).ToList();
            // Ohne Netz bleiben die bisherigen Schlagzeilen stehen.
            if (loaded.Count > 0 || pages.Length == 0) posts = loaded;
            Show();
        }
        catch (OperationCanceledException) { }
    }

    // Fällt ein Medium aus, erscheinen die anderen trotzdem.
    private static async Task<IReadOnlyList<Post>> LoadAsync(string outlet, CancellationToken ct)
    {
        try { return (await Source.AuthorPostsAsync(outlet, null, ct)).Posts; }
        catch { return []; }
    }

    private void Show()
    {
        var settings = App.Store.Settings;
        var headlines = News.Pick(News.ForColumn(settings), posts, settings, DateTimeOffset.Now, count: 4);
        Visibility = headlines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var (card, list) = TrendsPanel.Section(Texts.News);
        foreach (var headline in headlines)
        {
            var post = headline.Post;
            list.Children.Add(TrendsPanel.Row(null, headline.Title, $"{post.AuthorName} · {PostView.Ago(post.CreatedAt)}", () => App.ShowThread(post.AtUri), lines: 3));
        }
        Content = card;
    }
}
