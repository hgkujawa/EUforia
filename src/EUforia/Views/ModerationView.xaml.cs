using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Stummgeschaltete Wörter, stummgeschaltete und blockierte Konten. Wörter und Konten liegen beim Konto, nicht in der App.</summary>
public sealed partial class ModerationView : Page
{
    private readonly CancellationTokenSource closed = new();
    private List<MutedWord> words = [];
    private bool busy;

    private static readonly (string Name, TimeSpan? Length)[] Durations =
        [(Texts.Forever, null), (Texts.For24Hours, TimeSpan.FromHours(24)), (Texts.For7Days, TimeSpan.FromDays(7)), (Texts.For30Days, TimeSpan.FromDays(30))];

    public ModerationView()
    {
        InitializeComponent();
        TargetBox.ItemsSource = new[] { Texts.MuteInTextAndTags, Texts.MuteInTagsOnly };
        TargetBox.SelectedIndex = 0;
        DurationBox.ItemsSource = Durations.Select(d => d.Name).ToList();
        DurationBox.SelectedIndex = 0;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        var signedIn = Source.CurrentDid is not null;
        SignedOut.Visibility = signedIn ? Visibility.Collapsed : Visibility.Visible;
        Sections.Visibility = signedIn ? Visibility.Visible : Visibility.Collapsed;
        if (!signedIn) return;
        // Erst die gemerkten Wörter, dann der Stand vom Konto.
        words = [.. App.Store.Settings.MutedWords];
        ShowWords();
        ShowFilters();
        WordsProgress.Visibility = Visibility.Visible;
        try
        {
            words = await Source.LoadMutedWordsAsync(closed.Token);
            ShowWords();
            ShowFilters();
        }
        catch (Exception) when (closed.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex); }
        WordsProgress.Visibility = Visibility.Collapsed;
    }

    private bool showingFilters;

    private static readonly (string Title, string Hint, bool Adult, Func<ContentFilters, LabelMode> Get, Func<ContentFilters, LabelMode, ContentFilters> Set)[] Labels =
    [
        (Texts.Porn, Texts.PornHint, true, f => f.Porn, (f, m) => f with { Porn = m }),
        (Texts.Sexual, Texts.SexualHint, true, f => f.Sexual, (f, m) => f with { Sexual = m }),
        (Texts.Nudity, Texts.NudityHint, true, f => f.Nudity, (f, m) => f with { Nudity = m }),
        (Texts.GraphicMedia, Texts.GraphicMediaHint, false, f => f.Graphic, (f, m) => f with { Graphic = m }),
    ];

    /// <summary>Je Art von Inhalt drei Knöpfe; ohne Zustimmung sind die für Erwachsene gesperrt und stehen auf Ukryj.</summary>
    private void ShowFilters()
    {
        showingFilters = true;
        var filters = App.Store.Settings.Content;
        AdultSwitch.IsOn = filters.AdultContent;
        AdultSwitch.OnContent = Texts.Allowed;
        AdultSwitch.OffContent = Texts.NotAllowed;
        LabelRows.Children.Clear();
        foreach (var (title, hint, adult, get, set) in Labels)
        {
            var row = new StackPanel { Spacing = 4 };
            row.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            row.Children.Add(new TextBlock { Text = hint, Style = (Style)Resources["Hint"] });
            var choice = new RadioButtons { MaxColumns = 3, IsEnabled = !adult || filters.AdultContent };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(choice, title);
            foreach (var name in new[] { Texts.ModeShow, Texts.ModeWarn, Texts.ModeHide }) choice.Items.Add(name);
            var mode = adult && !filters.AdultContent ? LabelMode.Hide : get(filters);
            choice.SelectedIndex = (int)mode;
            choice.SelectionChanged += async (_, _) =>
            {
                // RadioButtons melden die Vorauswahl erst später; nur echte Änderungen speichern.
                var current = App.Store.Settings.Content;
                if (showingFilters || choice.SelectedIndex < 0 || (adult && !current.AdultContent) || (LabelMode)choice.SelectedIndex == get(current)) return;
                await SaveFiltersAsync(set(App.Store.Settings.Content, (LabelMode)choice.SelectedIndex));
            };
            row.Children.Add(choice);
            LabelRows.Children.Add(row);
        }
        showingFilters = false;
    }

    private async void OnAdultToggled(object sender, RoutedEventArgs e)
    {
        if (showingFilters || AdultSwitch.IsOn == App.Store.Settings.Content.AdultContent) return;
        await SaveFiltersAsync(App.Store.Settings.Content with { AdultContent = AdultSwitch.IsOn });
        ShowFilters();
    }

    private async Task SaveFiltersAsync(ContentFilters filters)
    {
        ErrorBar.IsOpen = false;
        ContentPanel.IsHitTestVisible = false;
        try { await Source.SaveContentFiltersAsync(filters); }
        catch (Exception ex)
        {
            ShowError(ex);
            ShowFilters();
        }
        ContentPanel.IsHitTestVisible = true;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => closed.Cancel();

    private void ShowError(Exception e)
    {
        ErrorBar.Message = App.Describe(e);
        ErrorBar.IsOpen = true;
    }

    private void ShowWords()
    {
        WordList.Children.Clear();
        if (words.Count == 0)
        {
            WordList.Children.Add(Note(Texts.NoMutedWords));
            return;
        }
        var now = DateTimeOffset.UtcNow;
        foreach (var word in words.OrderBy(w => w.Value, StringComparer.CurrentCultureIgnoreCase))
        {
            var details = word.TagsOnly ? Texts.MuteInTagsOnly : Texts.MuteInTextAndTags;
            if (word.Expires is { } at) details += " · " + (word.IsActive(now) ? Texts.Until(at) : Texts.Expired);
            WordList.Children.Add(Row(null, word.Value, details, Texts.Remove, async () =>
            {
                await SaveAsync([.. words.Where(w => w != word)]);
                return true;
            }));
        }
    }

    private void OnWordChanged(object sender, TextChangedEventArgs e) => AddButton.IsEnabled = !busy && WordBox.Text.Trim().TrimStart('#').Length > 0;

    private void OnWordKey(object sender, Microsoft.UI.Xaml.Input.KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter || !AddButton.IsEnabled) return;
        e.Handled = true;
        OnAdd(sender, e);
    }

    private async void OnAdd(object sender, RoutedEventArgs e)
    {
        var value = WordBox.Text.Trim();
        // "#tag" bedeutet: nur als Tag stummschalten, wie bei Bluesky.
        var tagsOnly = TargetBox.SelectedIndex == 1 || value.StartsWith('#');
        value = value.TrimStart('#').Trim();
        if (value.Length == 0) return;
        var length = Durations[Math.Max(0, DurationBox.SelectedIndex)].Length;
        var word = new MutedWord(value, tagsOnly, length is { } span ? DateTimeOffset.UtcNow + span : null);
        if (await SaveAsync([.. words.Where(w => !string.Equals(w.Value, value, StringComparison.OrdinalIgnoreCase)), word])) WordBox.Text = "";
    }

    private async Task<bool> SaveAsync(List<MutedWord> next)
    {
        if (busy) return false;
        busy = true;
        AddButton.IsEnabled = false;
        ErrorBar.IsOpen = false;
        try
        {
            await Source.SaveMutedWordsAsync(next);
            words = next;
            ShowWords();
            return true;
        }
        catch (Exception ex) { ShowError(ex); return false; }
        finally
        {
            busy = false;
            OnWordChanged(this, null!);
        }
    }

    private readonly HashSet<Expander> loaded = [];

    private async void OnExpanding(Expander sender, ExpanderExpandingEventArgs args)
    {
        if (!loaded.Add(sender)) return;
        var blocked = sender == BlockedSection;
        var list = blocked ? BlockedList : MutedList;
        list.Children.Add(new ProgressRing { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left });
        try
        {
            var all = new List<Profile>();
            string? cursor = null;
            // Wenige Seiten reichen; wer mehr hat, sieht die ersten 500.
            for (var i = 0; i < 5; i++)
            {
                var (profiles, next) = await Source.ModeratedAccountsAsync(blocked, cursor, closed.Token);
                all.AddRange(profiles);
                if (next is null || next == cursor) break;
                cursor = next;
            }
            list.Children.Clear();
            if (all.Count == 0) list.Children.Add(Note(blocked ? Texts.NoBlockedAccounts : Texts.NoMutedAccounts));
            foreach (var profile in all)
                list.Children.Add(Row(profile, profile.Name, "@" + profile.Handle, blocked ? Texts.UnblockAccount : Texts.UnmuteAccount, async () =>
                {
                    if (blocked)
                    {
                        if (profile.BlockUri is { } uri) await App.Actions.UnrelateAsync(uri);
                    }
                    else await App.Actions.MuteAccountAsync(profile.Did, false);
                    return true;
                }));
        }
        catch (Exception) when (closed.IsCancellationRequested) { }
        catch (Exception ex)
        {
            list.Children.Clear();
            loaded.Remove(sender);
            ShowError(ex);
        }
    }

    private bool listsLoaded;

    private async void OnListsExpanding(Expander sender, ExpanderExpandingEventArgs args)
    {
        if (listsLoaded) return;
        listsLoaded = true;
        ListList.Children.Add(new ProgressRing { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Left });
        try
        {
            var lists = (await Source.SubscribedListsAsync(true, closed.Token)).Concat(await Source.SubscribedListsAsync(false, closed.Token))
                .DistinctBy(l => l.Uri).ToList();
            ListList.Children.Clear();
            if (lists.Count == 0) ListList.Children.Add(Note(Texts.NoModerationLists));
            foreach (var list in lists)
            {
                var row = Row(null, list.Name, $"{(list.BlockUri is not null ? Texts.ListBlocked : Texts.ListMuted)} · @{list.Creator}", Texts.Unsubscribe, async () =>
                {
                    await Source.UnsubscribeAsync(list);
                    return true;
                });
                ListList.Children.Add(row);
            }
        }
        catch (Exception) when (closed.IsCancellationRequested) { }
        catch (Exception ex)
        {
            ListList.Children.Clear();
            listsLoaded = false;
            ShowError(ex);
        }
    }

    private static TextBlock Note(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Margin = new(0, 4, 0, 4),
        Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };

    /// <summary>Eine Zeile mit Bild (bei Konten), Name, Zusatz und einem Knopf, der die Zeile nach Erfolg entfernt.</summary>
    private Grid Row(Profile? profile, string title, string details, string action, Func<Task<bool>> run)
    {
        var row = new Grid { ColumnSpacing = 12, Padding = new(0, 6, 0, 6) };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        if (profile is not null)
        {
            var picture = new PersonPicture { Width = 36, Height = 36, DisplayName = profile.Name };
            if (profile.Avatar is { } avatar) picture.ProfilePicture = new BitmapImage(avatar) { DecodePixelWidth = 72 };
            var open = new Button { Content = picture, Padding = new(0), Background = null, BorderThickness = new(0), CornerRadius = new(18) };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(open, Texts.OpenProfile(profile.Name));
            open.Click += (_, _) => App.ShowProfile(profile.Did);
            row.Children.Add(open);
        }
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        text.Children.Add(new TextBlock
        {
            Text = details, TextTrimming = TextTrimming.CharacterEllipsis, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        var button = new Button { Content = action, VerticalAlignment = VerticalAlignment.Center };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, $"{action}: {title}");
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                // Wörter zeigt ShowWords neu, Konten und Listen verschwinden hier.
                if (await run() && row.Parent is Panel panel && panel != WordList) panel.Children.Remove(row);
            }
            catch (Exception ex) { ShowError(ex); }
            button.IsEnabled = true;
        };
        Grid.SetColumn(button, 2);
        row.Children.Add(button);
        return row;
    }
}
