using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Rechte Spalte: worüber auf Bluesky weltweit gerade am meisten geschrieben wird. Lässt sich in den Einstellungen ausschalten.</summary>
public sealed partial class TopicsPanel : UserControl
{
    private const int Shown = 5;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer timer;
    private CancellationTokenSource loading = new();
    private IReadOnlyList<Topic> topics = [];
    private bool on;

    public TopicsPanel()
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
            if (on == Wanted) Show();
            else await LoadAsync();
        });
    }

    private static bool Wanted => App.Store.Settings.ShowTopics && Source.CurrentDid is not null;

    private async Task LoadAsync()
    {
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        on = Wanted;
        if (!on)
        {
            topics = [];
            Show();
            return;
        }
        try
        {
            // Die Startseite hat Vorrang.
            if (topics.Count == 0) await Task.Delay(1000, ct);
            var loaded = await Handles.TopicsAsync(ct);
            if (ct.IsCancellationRequested) return;
            topics = loaded;
            Show();
        }
        // Ohne Netz bleiben die bisherigen Themen stehen.
        catch { }
    }

    private void Show()
    {
        var (card, list) = TrendsPanel.Section(Texts.Topics);
        foreach (var topic in topics.Where(t => !t.IsMuted(App.Store.Settings, DateTimeOffset.UtcNow)).OrderByDescending(t => t.Posts).Take(Shown))
            list.Children.Add(TrendsPanel.Row(null, topic.Title, Texts.PostsCount(topic.Posts), () => App.ShowTopic(topic), lines: 2));
        Visibility = list.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        Content = card;
    }
}
