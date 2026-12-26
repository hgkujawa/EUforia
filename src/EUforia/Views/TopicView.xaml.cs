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
        // Die Beiträge sind meist englisch. Wer ein Thema öffnet, will sie sehen, also gilt der Sprachfilter nicht, wohl aber alles Stummgeschaltete.
        Posts.Start(async (cursor, ct) =>
        {
            var page = await Source.FeedAsync(topic.FeedUri, cursor, ct);
            var settings = App.Store.Settings;
            return page with { Posts = [.. page.Posts.Where(p => !p.AuthorIsMuted && !settings.Mutes(p) && !settings.HiddenPosts.Contains(p.AtUri))] };
        }, filter: false);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Posts.Start(null);
    }
}
