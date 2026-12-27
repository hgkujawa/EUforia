using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Liste von Konten mit Nachladen und Knopf zum Folgen, für die Suche, Follower und Gefolgte.</summary>
public sealed partial class PeopleListView : UserControl
{
    private readonly HashSet<string> seen = [];
    private Func<string?, CancellationToken, Task<PeoplePage>>? load;
    private CancellationTokenSource loading = new();
    private string? cursor;

    private bool attached;

    /// <summary>Steht über den Konten und rollt mit.</summary>
    public object? Top { get => TopContent.Content; set => TopContent.Content = value; }

    public PeopleListView()
    {
        InitializeComponent();
        People.Loaded += (_, _) =>
        {
            if (attached || PostListView.FindScroller(People) is not { } scroller) return;
            attached = true;
            EndlessScroll.Attach(scroller, MoreButton, async () => await LoadAsync(), () => ErrorBar.IsOpen);
        };
    }

    /// <summary>Beginnt von vorn; ohne load wird die Liste nur geleert. incomplete zeigt den Hinweis auf eine neue Anmeldung.</summary>
    public async void Start(Func<string?, CancellationToken, Task<PeoplePage>>? load, bool incomplete = false)
    {
        loading.Cancel();
        loading = new();
        this.load = load;
        cursor = null;
        seen.Clear();
        People.Items.Clear();
        Hint.Visibility = incomplete ? Visibility.Visible : Visibility.Collapsed;
        ErrorBar.IsOpen = Progress.IsActive = false;
        FooterText.Text = "";
        MoreButton.Visibility = Visibility.Collapsed;
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (load is not { } next) return;
        var ct = loading.Token;
        ErrorBar.IsOpen = false;
        MoreButton.Visibility = Visibility.Collapsed;
        Progress.IsActive = true;
        try
        {
            // Manche Seiten sind leer, weil der Dienst Konten auslässt; dann gleich weiter.
            for (var i = 0; i < 5; i++)
            {
                var page = await next(cursor, ct);
                if (ct.IsCancellationRequested) return;
                var before = People.Items.Count;
                foreach (var person in page.People.Where(p => seen.Add(p.Did))) People.Items.Add(Row(person));
                var atEnd = page.Cursor is null || page.Cursor == cursor;
                cursor = page.Cursor;
                MoreButton.Visibility = atEnd ? Visibility.Collapsed : Visibility.Visible;
                if (atEnd || People.Items.Count > before) break;
            }
            FooterText.Text = People.Items.Count == 0 && MoreButton.Visibility == Visibility.Collapsed ? Texts.NoPeople : "";
        }
        catch (Exception) when (ct.IsCancellationRequested) { return; }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
            MoreButton.Visibility = Visibility.Visible;
        }
        Progress.IsActive = false;
    }

    private static Grid Row(Profile person)
    {
        var row = new Grid { ColumnSpacing = 12, RowSpacing = 4, Tag = person.Did };
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.RowDefinitions.Add(new() { Height = GridLength.Auto });
        row.RowDefinitions.Add(new() { Height = GridLength.Auto });
        row.Children.Add(AccountRow.Create(person, 44));
        AutomationProperties.SetName(row, person.Name + ", @" + person.Handle);
        if (person.Description.Length > 0)
        {
            var about = new TextBlock
            {
                Text = person.Description.ReplaceLineEndings(" "), TextWrapping = TextWrapping.Wrap, MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new(56, 0, 0, 0),
            };
            Grid.SetRow(about, 1);
            Grid.SetColumnSpan(about, 2);
            row.Children.Add(about);
        }
        // Ohne Angabe, ob man dem Konto schon folgt, gäbe es sonst doppelte Einträge.
        if (person.KnowsRelation && person.BlockUri is null && Source.CurrentDid is { } own && own != person.Did)
        {
            var button = FollowButton(person);
            Grid.SetColumn(button, 1);
            row.Children.Add(button);
        }
        return row;
    }

    private static Button FollowButton(Profile person)
    {
        var button = new Button { VerticalAlignment = VerticalAlignment.Center, CornerRadius = new(16), MinHeight = 32, Padding = new(14, 0, 14, 0) };
        void Show()
        {
            button.Content = person.YouFollow ? Texts.YouFollowThem : person.FollowsYou ? Texts.FollowBack : Texts.Follow;
            button.Style = person.YouFollow ? null : (Style)Application.Current.Resources["AccentButtonStyle"];
            var hint = person.YouFollow ? Texts.Unfollow : (string)button.Content;
            ToolTipService.SetToolTip(button, hint);
            AutomationProperties.SetName(button, $"{hint}: {person.Name}");
        }
        Show();
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                if (person.FollowUri is { } uri)
                {
                    await App.Actions.UnrelateAsync(uri);
                    person = person with { FollowUri = null };
                }
                else person = person with { FollowUri = await App.Actions.RelateAsync("app.bsky.graph.follow", person.Did) };
                Show();
            }
            catch (Exception e) { App.ShowError(e); }
            button.IsEnabled = true;
        };
        return button;
    }

    private void OnItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Grid { Tag: string did }) App.ShowProfile(did);
    }

    private void OnSignIn(object sender, RoutedEventArgs e) => App.ShowSignIn(adding: true);

    private async void OnMore(object sender, RoutedEventArgs e) => await LoadAsync();
}
