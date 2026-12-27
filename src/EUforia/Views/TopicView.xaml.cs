using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Beiträge zu einem Thema, über das auf Bluesky gerade viel geschrieben wird.</summary>
public sealed partial class TopicView : Page
{
    public TopicView() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var topic = (Topic)e.Parameter;
        TopicTitle.Text = topic.Title;
        TopicDescription.Text = topic.Description;
        TopicDescription.Visibility = topic.Description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Posts.Start((cursor, ct) => Source.OpenedFeedAsync(topic.FeedUri, cursor, ct), filter: false);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Posts.Start(null);
    }
}
