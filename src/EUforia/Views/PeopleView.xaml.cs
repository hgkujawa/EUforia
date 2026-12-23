using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed record PeopleRequest(string Did, string Name, bool Follows);

/// <summary>Wer einem Konto folgt und wem es folgt.</summary>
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
        var follows = last.TryGetValue(request, out var tab) ? (bool)tab : request.Follows;
        Tabs.SelectedItem = follows ? FollowsTab : FollowersTab;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => People.Start(null);

    private void OnTab(SelectorBar sender, SelectorBarSelectionChangedEventArgs e)
    {
        if (request is not { } shown || sender.SelectedItem is null) return;
        var follows = sender.SelectedItem == FollowsTab;
        last.AddOrUpdate(shown, follows);
        People.Start((cursor, ct) => Source.PeopleAsync(shown.Did, follows, cursor, ct), incomplete: !Source.CanListPeople);
    }
}
