using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace EUforia.Views;

/// <summary>Eigene Auswahl für Emojis, denn die von Windows hat keine Länderflaggen. Bleibt offen, damit man mehrere nehmen kann.</summary>
public sealed partial class EmojiPicker : UserControl
{
    private const int People = 2;
    private readonly TextBox box;
    private List<string> recent = [];
    private bool changed;

    private EmojiPicker(TextBox box)
    {
        this.box = box;
        InitializeComponent();
        string[] signs = ["🕘", "😀", "👋", "🐻", "🍔", "✈️", "⚽", "💡", "❤️", "🇪🇺"];
        for (var i = 0; i < signs.Length; i++)
        {
            var tab = new TextBlock { Text = signs[i], FontFamily = FlagText.EmojiFont(signs[i]), FontSize = 18 };
            AutomationProperties.SetName(tab, Texts.EmojiGroups[i]);
            var item = new ListViewItem { Content = tab };
            AutomationProperties.SetName(item, Texts.EmojiGroups[i]);
            ToolTipService.SetToolTip(item, Texts.EmojiGroups[i]);
            Tabs.Items.Add(item);
        }
    }

    /// <summary>Öffnet die Auswahl am Knopf; was man nimmt, kommt an die Schreibmarke im Textfeld.</summary>
    public static void Show(FrameworkElement button, TextBox box)
    {
        var picker = new EmojiPicker(box);
        var flyout = new Flyout { Content = picker, Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.TopEdgeAlignedLeft };
        flyout.Opened += (_, _) => picker.SearchText.Focus(FocusState.Programmatic);
        flyout.Closed += (_, _) =>
        {
            if (picker.changed) App.Store.SaveSettings(App.Store.Settings with { RecentEmojis = picker.recent });
            box.Focus(FocusState.Programmatic);
        };
        picker.Fit(button);
        picker.recent = App.Store.Settings.RecentEmojis;
        picker.Tabs.SelectedIndex = picker.recent.Count > 0 ? 0 : 1;
#if DEBUG
        // "--tones" zeigt im Demo-Modus die Hautfarben des ersten Emojis, wie nach einem Rechtsklick darauf.
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--tones"))
            picker.Items.ContainerContentChanging += (_, e) =>
            {
                if (e.ItemIndex != 0 || e.InRecycleQueue) return;
                    // Das Ereignis selbst gilt später nicht mehr, deshalb den Behälter gleich herausnehmen.
                    var container = e.ItemContainer;
                    picker.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => { if (container.ContentTemplateRoot is Grid cell) picker.ShowTones(cell.Children[0]); });
            };
#endif
        flyout.ShowAt(button);
    }

    // In kleinen Fenstern kleiner, sonst wären der Rand und die unterste Reihe abgeschnitten.
    private void Fit(FrameworkElement button)
    {
        const double Around = 40;
        var window = button.XamlRoot.Size;
        var top = button.TransformToVisual(null).TransformPoint(default).Y;
        Area.Width = Math.Min(384, window.Width - Around);
        Area.Height = Math.Clamp(Math.Max(top, window.Height - top - button.ActualHeight) - Around, 220, 420);
        foreach (ListViewItem tab in Tabs.Items) tab.Width = Math.Floor(Area.Width / Tabs.Items.Count);
    }

    private void OnTab(object sender, SelectionChangedEventArgs e)
    {
        if (Tabs.SelectedIndex < 0) return;
        if (SearchText.Text.Length > 0) SearchText.Text = "";
        ShowItems();
    }

    private void OnSearch(object sender, TextChangedEventArgs e) => ShowItems();

    private void ShowItems()
    {
        var searching = SearchText.Text.Trim().Length > 0;
        // Während man sucht, ist kein Reiter gewählt; danach geht es dort weiter, wo man war.
        if (searching && Tabs.SelectedIndex >= 0) { lastTab = Tabs.SelectedIndex; Tabs.SelectedIndex = -1; }
        else if (!searching && Tabs.SelectedIndex < 0) { Tabs.SelectedIndex = lastTab; return; }
        Items.ItemsSource = searching ? EmojiList.Find(SearchText.Text)
            : Tabs.SelectedIndex == 0 ? recent.Select(Known).ToList() : EmojiList.Groups[Tabs.SelectedIndex - 1];
        var empty = Items.Items.Count == 0;
        EmptyText.Text = searching ? Texts.NoEmojis : Texts.NoRecentEmojis;
        EmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        if (!empty) Items.ScrollIntoView(Items.Items[0]);
        Tones.Visibility = Visibility.Collapsed;
        Hint.Visibility = Tabs.SelectedIndex == People ? Visibility.Visible : Visibility.Collapsed;
    }

    private int lastTab = 1;

    // Zuletzt verwendete können eine Hautfarbe haben; Name und weitere Farben kommen vom Emoji ohne.
    private static EmojiItem Known(string emoji) =>
        EmojiList.Groups.SelectMany(g => g).FirstOrDefault(e => e.Text == emoji || e.Light is not null && e.Tones.Contains(emoji)) is { } item
            ? item with { Text = emoji } : new(emoji, null, emoji, []);

    private void OnPick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EmojiItem item) Insert(item.Text);
    }

    private void OnSearchKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter || SearchText.Text.Trim().Length == 0 || Items.Items.Count == 0) return;
        e.Handled = true;
        Insert(((EmojiItem)Items.Items[0]).Text);
    }

    private void Insert(string emoji)
    {
        var at = box.SelectionStart;
        if (box.MaxLength > 0 && box.Text.Length - box.SelectionLength + emoji.Length > box.MaxLength) return;
        box.SelectedText = emoji;
        box.Select(at + emoji.Length, 0);
        recent = EmojiList.Remember(recent, emoji);
        changed = true;
    }

    // Rechtsklick, langes Drücken oder die Menütaste: unten erscheinen die Hautfarben.
    private void OnTones(UIElement sender, ContextRequestedEventArgs e) => e.Handled = ShowTones(e.OriginalSource);

    private bool ShowTones(object source)
    {
        var item = source switch
        {
            GridViewItem { Content: EmojiItem focused } => focused,
            FrameworkElement { DataContext: EmojiItem clicked } => clicked,
            _ => null,
        };
        if (item?.Light is null) return false;
        Tones.Children.Clear();
        // Bei zuletzt verwendeten ist die Farbe schon im Text, deshalb vom Emoji ohne Farbe ausgehen.
        var plain = EmojiList.Groups.SelectMany(g => g).First(p => p.Light == item.Light);
        foreach (var tone in plain.Tones)
        {
            var button = new Button
            {
                Content = new TextBlock { Text = tone, FontFamily = FlagText.EmojiFont(tone), FontSize = 22 }, Width = 40, Height = 40, Padding = new(0),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent), BorderThickness = new(0),
            };
            AutomationProperties.SetName(button, plain.Name + " " + tone);
            button.Click += (_, _) => Insert(tone);
            Tones.Children.Add(button);
        }
        Hint.Visibility = Visibility.Collapsed;
        Tones.Visibility = Visibility.Visible;
        return true;
    }
}
