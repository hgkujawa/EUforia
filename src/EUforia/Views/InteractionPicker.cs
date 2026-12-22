using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>
/// Wer kommentieren und zitieren darf, wie bei Bluesky: alle, niemand oder einzelne Gruppen.
/// Wird eine Gruppe gewählt, gilt "alle" nicht mehr; ist keine mehr gewählt, darf niemand.
/// </summary>
public sealed partial class InteractionPicker : StackPanel
{
    private static int groups;
    private readonly RadioButton anyone, nobody;
    private readonly CheckBox followers, following, mentioned;
    private readonly StackPanel lists = new();
    private readonly TextBlock noLists;
    private readonly ToggleSwitch quotes;
    private readonly List<(UserList List, CheckBox Box)> listBoxes = [];
    private List<UserList>? ownLists;
    private InteractionSettings value = new();
    private bool updating;

    public event Action<InteractionSettings>? Changed;

    public InteractionPicker()
    {
        Spacing = 2;
        var group = $"comments{++groups}";
        Children.Add(Heading(Texts.WhoCanComment));
        anyone = new RadioButton { Content = Texts.Anyone, GroupName = group };
        anyone.Checked += (_, _) => Pick(new InteractionSettings { AllowQuotes = value.AllowQuotes });
        nobody = new RadioButton { Content = Texts.Nobody, GroupName = group };
        nobody.Checked += (_, _) => Pick(new InteractionSettings { Anyone = false, AllowQuotes = value.AllowQuotes });
        Children.Add(anyone);
        Children.Add(nobody);
        followers = Box(Texts.YourFollowers, (v, on) => v with { Followers = on });
        following = Box(Texts.PeopleYouFollow, (v, on) => v with { Following = on });
        mentioned = Box(Texts.PeopleYouMention, (v, on) => v with { Mentioned = on });

        Children.Add(new TextBlock { Text = Texts.FromYourLists, Margin = new(0, 8, 0, 0), Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] });
        noLists = new TextBlock { Text = Texts.NoLists, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
        Children.Add(noLists);
        Children.Add(lists);

        quotes = new ToggleSwitch { Header = Texts.AllowQuotes, OnContent = Texts.Allowed, OffContent = Texts.NotAllowed, Margin = new(0, 12, 0, 0) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(quotes, Texts.AllowQuotes);
        quotes.Toggled += (_, _) => { if (!updating) Pick(value with { AllowQuotes = quotes.IsOn }); };
        Children.Add(quotes);

        Loaded += async (_, _) => await LoadListsAsync();
        ShowLists();
        Show();
    }

    public InteractionSettings Value
    {
        get => value;
        set { this.value = value; ShowLists(); Show(); }
    }

    private static TextBlock Heading(string text) =>
        new() { Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new(0, 0, 0, 4) };

    private CheckBox Box(string text, Func<InteractionSettings, bool, InteractionSettings> set)
    {
        var box = new CheckBox { Content = text };
        box.Click += (_, _) => Pick(set(value, box.IsChecked == true) with { Anyone = false });
        Children.Add(box);
        return box;
    }

    private async Task LoadListsAsync()
    {
        if (ownLists is not null) return;
        try { ownLists = await Source.OwnListsAsync(default); }
        catch { ownLists = []; }
        ShowLists();
        Show();
    }

    // Eigene Listen und dazu gewählte, die gerade nicht geladen werden konnten.
    private void ShowLists()
    {
        var all = (ownLists ?? []).Concat(value.Lists).DistinctBy(l => l.Uri).ToList();
        if (all.Select(l => l.Uri).SequenceEqual(listBoxes.Select(b => b.List.Uri))) return;
        lists.Children.Clear();
        listBoxes.Clear();
        foreach (var list in all)
        {
            var box = new CheckBox { Content = list.Name };
            box.Click += (_, _) => Pick(value with
            {
                Anyone = false,
                Lists = [.. value.Lists.Where(l => l.Uri != list.Uri), .. box.IsChecked == true ? new[] { list } : []],
            });
            lists.Children.Add(box);
            listBoxes.Add((list, box));
        }
        noLists.Visibility = all.Count == 0 && ownLists is not null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Pick(InteractionSettings next)
    {
        if (updating) return;
        value = next;
        Show();
        Changed?.Invoke(value);
    }

    private void Show()
    {
        updating = true;
        anyone.IsChecked = value.Anyone;
        nobody.IsChecked = value.Nobody;
        followers.IsChecked = !value.Anyone && value.Followers;
        following.IsChecked = !value.Anyone && value.Following;
        mentioned.IsChecked = !value.Anyone && value.Mentioned;
        foreach (var (list, box) in listBoxes) box.IsChecked = !value.Anyone && value.Lists.Any(l => l.Uri == list.Uri);
        quotes.IsOn = value.AllowQuotes;
        updating = false;
    }
}
