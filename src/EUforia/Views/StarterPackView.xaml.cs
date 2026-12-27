using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Ein Startpaket mit seinen Konten und Feeds.</summary>
public sealed partial class StarterPackView : Page
{
    private StarterPack? pack;
    private bool shown;

    public StarterPackView() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        shown = true;
        Show(pack = (StarterPack)e.Parameter);
        Load();
        // Feeds und Zahl der Konten stehen nur im einzeln geladenen Paket. Ohne sie geht es auch.
        try
        {
            if (await Handles.StarterPackAsync(pack.Uri, default) is { } full && shown) Show(full);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        shown = false;
        People.Start(null);
    }

    private void Load() => People.Start((cursor, ct) => Source.ListPeopleAsync(pack!.ListUri, cursor, ct));

    private void Show(StarterPack pack)
    {
        PackName.ShowText(pack.Name);
        Creator.Content = Texts.FeedBy(pack.CreatorHandle) + (pack.Count is { } count ? " · " + Texts.AccountsCount(count) : "");
        Description.ShowText(pack.Description);
        Description.Visibility = pack.Description.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        FollowAllButton.Visibility = Source.CurrentDid is null ? Visibility.Collapsed : Visibility.Visible;
        Feeds.Children.Clear();
        foreach (var feed in pack.Feeds) Feeds.Children.Add(FeedRow.Create(feed, () => { }));
        Feeds.Visibility = pack.Feeds.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnCreator(object sender, RoutedEventArgs e) => App.ShowProfile(pack!.CreatorDid);

    private async void OnFollowAll(object sender, RoutedEventArgs e)
    {
        FollowAllButton.IsEnabled = false;
        var done = 0;
        try
        {
            List<Profile> people = [];
            string? cursor = null;
            // Pakete haben höchstens 150 Konten, die Grenze schützt nur vor endlosen Antworten.
            for (var i = 0; i < 10; i++)
            {
                var page = await Source.ListPeopleAsync(pack!.ListUri, cursor, default);
                people.AddRange(page.People);
                if (page.Cursor is null || page.Cursor == cursor) break;
                cursor = page.Cursor;
            }
            var missing = StarterPack.ToFollow(people, Source.CurrentDid);
            if (!shown) return;
            if (missing.Count == 0) { App.ShowNotice(Texts.FollowAllDone); return; }
            if (!await Confirm.AskAsync(this, Texts.FollowAll, Texts.FollowAllQuestion(missing.Count), Texts.Follow)) return;
            var did = Source.CurrentDid;
            foreach (var person in missing)
            {
                // Wer die Seite verlässt oder das Konto wechselt, bricht damit ab.
                if (!shown || Source.CurrentDid != did) break;
                FollowAllButton.Content = $"{done + 1}/{missing.Count}";
                await App.Actions.RelateAsync("app.bsky.graph.follow", person.Did);
                done++;
            }
        }
        catch (Exception ex) { App.ShowError(ex); }
        finally
        {
            FollowAllButton.Content = Texts.FollowAll;
            FollowAllButton.IsEnabled = true;
        }
        if (done == 0) return;
        App.ShowNotice(Texts.FollowedNow(done));
        if (shown) Load();
    }
}
