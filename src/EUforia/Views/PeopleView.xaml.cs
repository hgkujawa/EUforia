using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed record PeopleRequest(string Did, string Name, bool Follows)
{
    /// <summary>Statt der Follower: wem dieser Beitrag gefällt und (bei Follows) wer ihn geteilt hat.</summary>
    public string? PostUri { get; init; }
    public IReadOnlyList<Actor> Known { get; init; } = [];
}

/// <summary>Wer einem Konto folgt und wem es folgt, oder wem ein Beitrag gefällt und wer ihn geteilt hat.</summary>
public sealed partial class PeopleView : Page
{
    private PeopleRequest? request;
    // Welcher Tab beim Zurückgehen wieder offen ist, je Eintrag im Verlauf.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<PeopleRequest, object> last = [];

    public PeopleView() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        request = (PeopleRequest)e.Parameter;
        Header.Title = request.Name;
        (FollowersTab.Text, FollowsTab.Text) = request.PostUri is null ? (Texts.Followers, Texts.TheyFollow) : (Texts.TabLikes, Texts.SharedBy);
        var follows = last.TryGetValue(request, out var tab) ? (bool)tab : request.Follows;
        Tabs.SelectedItem = follows ? FollowsTab : FollowersTab;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => People.Start(null);

    private void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        if (request is not { } shown || sender.SelectedItem is null) return;
        var follows = sender.SelectedItem == FollowsTab;
        last.AddOrUpdate(shown, follows);
        if (shown.PostUri is { } uri) People.Start((cursor, ct) => ReactionsAsync(shown, uri, follows, cursor, ct));
        else People.Start((cursor, ct) => Source.PeopleAsync(shown.Did, follows, cursor, ct), incomplete: !Source.CanListPeople);
    }

    private static async Task<PeoplePage> ReactionsAsync(PeopleRequest shown, string uri, bool reposts, string? cursor, CancellationToken ct)
    {
        var page = await Handles.ReactionsAsync(uri, reposts, cursor, ct);
        if (cursor is not null || reposts != shown.Follows) return page;
        return page with { People = PeoplePage.Merge([.. shown.Known.Select(a => new Profile(a.Name, a.Handle, a.Avatar) { Did = a.Did })], page.People) };
    }
}
