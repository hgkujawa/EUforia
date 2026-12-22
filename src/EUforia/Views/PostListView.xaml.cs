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
            // Erst nach gut zwei Bildschirmhöhen lohnt sich der Knopf.
            scroller.ViewChanged += (_, _) => TopButton.Visibility = found.VerticalOffset > 2 * found.ViewportHeight ? Visibility.Visible : Visibility.Collapsed;
        };
    }

    private ScrollViewer? scroller;

    // Ohne Animation, sonst müsste die Liste auf dem Weg alle Beiträge noch einmal aufbauen.
    private void OnTop(object sender, RoutedEventArgs e) => scroller?.ChangeView(null, 0, null, true);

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
        timeline = load is null ? null : new(load, filter ? App.Store.Settings : null);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (timeline is not { } current) return;
        var ct = loading.Token;
        ErrorBar.IsOpen = false;
        MoreButton.Visibility = Visibility.Collapsed;
        FooterText.Text = "";
        ShowSkeleton(posts.Count == 0);
        Progress.IsActive = posts.Count > 0;
        try
        {
            var next = await current.NextAsync(ct);
            if (ct.IsCancellationRequested) return;
            foreach (var post in next)
            {
                App.Actions.Refresh(post);
                posts.Add(post);
            }
            FooterText.Text = ((current.AtEnd ? posts.Count == 0 ? Texts.NoPosts : Texts.EndOfList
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

    private static ScrollViewer? FindScroller(DependencyObject parent)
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
