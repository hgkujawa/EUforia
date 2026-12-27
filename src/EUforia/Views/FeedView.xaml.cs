using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Ein Feed zum Ansehen, bevor man ihn auf der Startseite anheftet.</summary>
public sealed partial class FeedView : Page
{
    public FeedView() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        var info = (FeedInfo)e.Parameter;
        Details.Child = FeedRow.Create(info.Feed.Name, info.Feed.Avatar, Texts.FeedBy(info.CreatorHandle), info.Description, FeedRow.PinButton(info.Feed, () => { }));
        Posts.Start((cursor, ct) => Source.OpenedFeedAsync(info.Feed.Uri, cursor, ct), filter: false);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => Posts.Start(null);
}
