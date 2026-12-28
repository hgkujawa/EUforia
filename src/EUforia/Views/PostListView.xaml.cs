using System.Collections.ObjectModel;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Liste von Beiträgen mit Sprachfilter und Nachladen, für Startseite, Suche und Profile.</summary>
public sealed partial class PostListView : UserControl
{
    private readonly ObservableCollection<Post> posts = [];
    private FilteredTimeline? timeline;
    private Func<FilteredTimeline>? create;
    private Func<string?, CancellationToken, Task<TimelinePage>>? source;
    // Schon einmal als neu gemeldet, damit derselbe Beitrag nicht immer wieder den Hinweis auslöst.
    private readonly HashSet<string> announced = [];
    private bool refreshing;
    private CancellationTokenSource loading = new();

    // Klick irgendwo auf den Beitrag öffnet die Unterhaltung. Knöpfe darin lösen kein ItemClick aus, Links im Text schon.
    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Post post) PostView.OpenUnlessLink(DispatcherQueue, post);
    }

    public PostListView()
    {
        InitializeComponent();
        PostList.ItemsSource = posts;
        PostList.Loaded += (_, _) =>
        {
            if (scroller is not null || FindScroller(PostList) is not { } found) return;
            scroller = found;
            EndlessScroll.Attach(found, MoreButton, async () => await LoadAsync(), () => ErrorBar.IsOpen || posts.Count == 0);
            // Erst nach gut zwei Bildschirmhöhen lohnt sich der Knopf.
            scroller.ViewChanged += (_, _) =>
            {
                var now = found.VerticalOffset > 2 * found.ViewportHeight;
                if (now == farDown) return;
                farDown = now;
                ShowTop();
            };
        };
        Loaded += (_, _) => { onScreen = true; ShowTop(); };
        Unloaded += (_, _) => { onScreen = false; ShowTop(); };
        RegisterPropertyChangedCallback(VisibilityProperty, (_, _) => ShowTop());
    }

    private bool farDown;
    private bool onScreen;

    /// <summary>Die sichtbare Liste, wenn sie weit nach unten gerollt ist. Für den Pfeil in der rechten Spalte.</summary>
    internal static PostListView? TopList { get; private set; }

    internal static event Action? TopListChanged;

    /// <summary>Wahr, solange die rechte Spalte den Pfeil zeigt; sonst steht er in der Liste.</summary>
    internal static bool TopIsOutside { get; set; }

    internal void ShowTop()
    {
        var wanted = farDown && onScreen && Visibility == Visibility.Visible;
        TopButton.Visibility = wanted && !TopIsOutside ? Visibility.Visible : Visibility.Collapsed;
        if (wanted) TopList = this;
        else if (TopList == this) TopList = null;
        TopListChanged?.Invoke();
    }

    internal void ScrollToTop() => scroller?.ChangeView(null, 0, null, true);

    private ScrollViewer? scroller;

    // Ohne Animation, sonst müsste die Liste auf dem Weg alle Beiträge noch einmal aufbauen.
    private void OnTop(object sender, RoutedEventArgs e) => ScrollToTop();

    /// <summary>Steht über den Beiträgen und rollt mit.</summary>
    public object? Header
    {
        get => PostList.Header;
        set
        {
            if (PostList.Header is FrameworkElement old) old.SizeChanged -= OnHeaderSize;
            PostList.Header = value;
            if (value is FrameworkElement header) header.SizeChanged += OnHeaderSize;
        }
    }

    /// <summary>Was unter einer leeren Liste steht, wenn nicht "Keine passenden Beiträge".</summary>
    public string? EmptyText { get; set; }

    // Das Profil erscheint erst während des Ladens; die Platzhalter rücken dann darunter.
    private void OnHeaderSize(object sender, SizeChangedEventArgs e) => PlaceSkeleton();

    private void PlaceSkeleton() => Skeleton.Margin = new(0, (Header as FrameworkElement)?.ActualHeight ?? 0, 0, 0);

    /// <summary>Beginnt von vorn. Ohne <paramref name="load"/> wird die Liste nur geleert.</summary>
    public async void Start(Func<string?, CancellationToken, Task<TimelinePage>>? load, bool filter = true)
    {
        loading.Cancel();
        loading = new();
        posts.Clear();
        ErrorBar.IsOpen = false;
        Progress.IsActive = false;
        FooterText.Text = "";
        MoreButton.Visibility = Visibility.Collapsed;
        refreshing = false;
        source = load;
        LoadedAt = DateTimeOffset.UtcNow;
        create = load is null ? null : () => new(async (cursor, ct) => await LongPosts.JoinAsync(await load(cursor, ct), Source.ThreadAsync, ct), filter ? App.Store.Settings : null);
        timeline = create?.Invoke();
        await LoadAsync();
    }

    /// <summary>Wahr, solange man noch ganz oben liest und durch neue Beiträge keine Leseposition verliert.</summary>
    internal bool IsAtTop => scroller is null || scroller.VerticalOffset < scroller.ViewportHeight / 2;

    /// <summary>Wann die Liste zuletzt von vorn geladen wurde.</summary>
    internal DateTimeOffset LoadedAt { get; private set; }

    /// <summary>Sieht nach, ob es neuere Beiträge gibt, ohne die Liste zu ändern.</summary>
    /// <param name="again">Auch melden, was schon einmal gemeldet wurde.</param>
    internal async Task<bool> HasNewAsync(bool again = false)
    {
        if (source is null || refreshing || posts.Count == 0 || timeline is not { } current) return false;
        var ct = loading.Token;
        try
        {
            var page = await source(null, ct);
            return !ct.IsCancellationRequested && timeline == current && current.NewIn(page).Count(p => announced.Add(p.AtUri) || again) > 0;
        }
        // Ohne Netz gibt es eben nichts Neues; beim nächsten Mal wieder.
        catch (Exception) { return false; }
    }

    /// <summary>Lädt neu, lässt die bisherigen Beiträge aber stehen, bis die neuen da sind. Ohne Netz bleibt alles, wie es war.</summary>
    internal async Task RefreshAsync()
    {
        if (create is null || refreshing) return;
        var next = create();
        if (posts.Count == 0)
        {
            loading.Cancel();
            loading = new();
            timeline = next;
            await LoadAsync();
            return;
        }
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        refreshing = true;
        MoreButton.Visibility = Visibility.Collapsed;
        Progress.IsActive = true;
        try
        {
            await next.NextAsync(ct, found =>
            {
                if (ct.IsCancellationRequested || found.Count == 0) return;
                if (timeline != next)
                {
                    timeline = next;
                    LoadedAt = DateTimeOffset.UtcNow;
                    posts.Clear();
                    ErrorBar.IsOpen = false;
                    FooterText.Text = "";
                    ScrollToTop();
                }
                foreach (var post in found)
                {
                    App.Actions.Refresh(post);
                    posts.Add(post);
                }
            });
        }
        // Gleich nach dem Aufwachen fehlt oft noch das Netz.
        catch (Exception) { }
        if (ct.IsCancellationRequested) return;
        refreshing = false;
        Progress.IsActive = false;
        MoreButton.Visibility = timeline is { AtEnd: false } ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Nimmt Beiträge heraus, die nach neuen Einstellungen stummgeschaltet sind, ohne neu zu laden.</summary>
    public void Filter(AppSettings settings)
    {
        timeline?.Use(settings);
        foreach (var post in posts.Where(p => settings.Mutes(p) || settings.HiddenPosts.Contains(p.AtUri)).ToList()) posts.Remove(post);
    }

    private async Task LoadAsync()
    {
        if (timeline is not { } current || refreshing) return;
        var ct = loading.Token;
        ErrorBar.IsOpen = false;
        MoreButton.Visibility = Visibility.Collapsed;
        FooterText.Text = "";
        ShowSkeleton(posts.Count == 0);
        Progress.IsActive = posts.Count > 0;
        try
        {
            // Schon Gefundenes gleich zeigen, auch wenn der Sprachfilter noch weitere Seiten braucht.
            await current.NextAsync(ct, found =>
            {
                if (ct.IsCancellationRequested || found.Count == 0) return;
                foreach (var post in found)
                {
                    App.Actions.Refresh(post);
                    posts.Add(post);
                }
                ShowSkeleton(false);
                Progress.IsActive = true;
            });
            if (ct.IsCancellationRequested) return;
            FooterText.Text = ((current.AtEnd ? posts.Count == 0 ? EmptyText ?? Texts.NoPosts : Texts.EndOfList
                    : posts.Count == 0 ? Texts.NoPostsYet : "")
                + (current.Hidden > 0 ? " " + Texts.HiddenByFilter(current.Hidden) : "")).Trim();
        }
        catch (Exception) when (ct.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
        }
        Progress.IsActive = false;
        ShowSkeleton(false);
        MoreButton.Visibility = current.AtEnd ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowSkeleton(bool show)
    {
        if (show && SkeletonPosts.Children.Count == 0)
        {
            // Unterschiedlich lange Zeilen, damit es nach Text aussieht.
            double[][] lines = [[0.9, 0.75, 0.4], [0.8, 0.55], [0.95, 0.85, 0.7, 0.3], [0.6, 0.45]];
            foreach (var widths in lines) SkeletonPosts.Children.Add(SkeletonPost(widths));
        }
        if (show)
        {
            // Von oben anfangen, die Platzhalter stehen gleich unter dem Kopf (etwa "Was gibt's Neues?" oder dem Profil).
            if (FindScroller(PostList) is { } scroller) scroller.ChangeView(null, 0, null, true);
            PlaceSkeleton();
        }
        Skeleton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show) Pulse.Begin(); else Pulse.Stop();
    }

    private Microsoft.UI.Xaml.Media.Animation.Storyboard Pulse => pulse ??= CreatePulse();
    private Microsoft.UI.Xaml.Media.Animation.Storyboard? pulse;

    // Sanftes Pulsieren der Platzhalter, solange geladen wird.
    private Microsoft.UI.Xaml.Media.Animation.Storyboard CreatePulse()
    {
        var animation = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
        {
            From = 1, To = 0.45, Duration = TimeSpan.FromSeconds(0.9), AutoReverse = true,
            RepeatBehavior = Microsoft.UI.Xaml.Media.Animation.RepeatBehavior.Forever,
        };
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(animation, SkeletonPosts);
        Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(animation, "Opacity");
        var board = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
        board.Children.Add(animation);
        return board;
    }

    internal static ScrollViewer? FindScroller(DependencyObject parent)
    {
        for (var i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? FindScroller(child)) is { } found) return found;
        }
        return null;
    }

    private static Grid SkeletonPost(double[] widths)
    {
        var fill = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ControlFillColorSecondaryBrush"];
        var post = new Grid
        {
            ColumnSpacing = 16, Padding = new(16, 16, 16, 20),
            BorderThickness = new(0, 0, 0, 1), BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"],
        };
        post.ColumnDefinitions.Add(new() { Width = new(48) });
        post.ColumnDefinitions.Add(new());
        post.Children.Add(new Border { Width = 48, Height = 48, CornerRadius = new(24), Background = fill, VerticalAlignment = VerticalAlignment.Top });
        var text = new Grid { RowSpacing = 10 };
        Grid.SetColumn(text, 1);
        text.ColumnDefinitions.Add(new());
        void Bar(int row, double width, double height)
        {
            text.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var bar = new Border { Height = height, CornerRadius = new(4), Background = fill, HorizontalAlignment = HorizontalAlignment.Left };
            // Breite als Anteil der Spalte, sobald sie bekannt ist.
            text.SizeChanged += (_, e) => bar.Width = Math.Max(0, e.NewSize.Width * width);
            Grid.SetRow(bar, row);
            text.Children.Add(bar);
        }
        Bar(0, 0.35, 14);
        for (var i = 0; i < widths.Length; i++) Bar(i + 1, widths[i], 12);
        post.Children.Add(text);
        return post;
    }

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync();
}
