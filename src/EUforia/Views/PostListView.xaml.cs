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
    }

    /// <summary>Steht über den Beiträgen und rollt mit.</summary>
    public object? Header { get => PostList.Header; set => PostList.Header = value; }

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
        Progress.IsActive = true;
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
        MoreButton.Visibility = current.AtEnd ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync();
}
