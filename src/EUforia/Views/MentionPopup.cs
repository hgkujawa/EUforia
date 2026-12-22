using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;

namespace EUforia.Views;

/// <summary>
/// Schlägt beim Tippen von "@name" passende Konten vor. Pfeiltasten wählen, Eingabe oder Tabulator übernimmt,
/// Escape schließt. Das Eingabefeld behält dabei immer den Fokus.
/// </summary>
public sealed class MentionPopup
{
    private const double PopupWidth = 320;

    private readonly TextBox box;
    private readonly StackPanel rows = new();
    private readonly Border frame;
    private readonly Popup popup;
    private IReadOnlyList<Profile> found = [];
    private int selected;
    private CancellationTokenSource search = new();

    // Nur im Suchfeld gesetzt: dort öffnet die Wahl das Profil, statt das Handle einzusetzen.
    private readonly Action<Profile>? open;

    public static void Attach(TextBox box) => _ = new MentionPopup(box, null);

    /// <summary>Im Suchfeld führt ein Vorschlag direkt zum Profil. Eingabe sucht weiter, solange keiner gewählt ist.</summary>
    public static void Attach(AutoSuggestBox search)
    {
        var attached = false;
        search.Loaded += (_, _) =>
        {
            if (attached || FindBox(search) is not { } inner) return;
            attached = true;
            _ = new MentionPopup(inner, profile => { search.Text = ""; App.ShowProfile(profile.Did); });
        };
    }

    private static TextBox? FindBox(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as TextBox ?? FindBox(child)) is { } found) return found;
        }
        return null;
    }

    // Im Suchfeld zählt nur eine Suche, die mit "@" beginnt.
    private (int Start, string Query)? Typed => open is null ? Mentions.At(box.Text, box.SelectionStart)
        : Mentions.At(box.Text, box.Text.Length) is { Start: 0 } whole ? whole : null;

    private MentionPopup(TextBox box, Action<Profile>? open)
    {
        this.box = box;
        this.open = open;
        frame = new Border
        {
            Child = rows, Width = PopupWidth, Padding = new(4), CornerRadius = new(8), BorderThickness = new(1),
        };
        popup = new Popup { Child = frame };
        box.TextChanged += (_, _) => Update();
        box.SelectionChanged += (_, _) => { if (popup.IsOpen && Typed is null) Close(); };
        box.LostFocus += (_, _) => Close();
        box.Unloaded += (_, _) => Close();
        box.PreviewKeyDown += OnKey;
    }

#if DEBUG
    /// <summary>Testfenster bekommen nie den Fokus, zeigen die Vorschläge aber trotzdem.</summary>
    internal static bool IgnoreFocus { get; set; }
    private bool HasFocus => IgnoreFocus || box.FocusState != FocusState.Unfocused;
#else
    private bool HasFocus => box.FocusState != FocusState.Unfocused;
#endif

    private void Close()
    {
        search.Cancel();
        popup.IsOpen = false;
    }

    private async void Update()
    {
        search.Cancel();
        if (!HasFocus || Typed is not { } mention) { Close(); return; }
        var current = search = new();
        try
        {
            // Erst fragen, wenn kurz nicht getippt wurde.
            await Task.Delay(200, current.Token);
            var profiles = await Handles.SuggestAsync(mention.Query, current.Token);
            if (current.IsCancellationRequested) return;
            if (profiles.Count == 0) { popup.IsOpen = false; return; }
            found = profiles;
            selected = open is null ? 0 : -1;
            Show(mention.Start);
        }
        // Vorschläge sind nur eine Hilfe: ohne Verbindung tippt man einfach weiter.
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
        {
            if (!current.IsCancellationRequested) popup.IsOpen = false;
        }
    }

    private void Show(int start)
    {
        if (box.XamlRoot is not { } root) return;
        frame.RequestedTheme = box.ActualTheme;
        frame.Background = (Brush)Application.Current.Resources["SolidBackgroundFillColorQuarternaryBrush"];
        frame.BorderBrush = (Brush)Application.Current.Resources["SurfaceStrokeColorDefaultBrush"];
        rows.Children.Clear();
        for (var i = 0; i < found.Count; i++)
        {
            var index = i;
            var button = new Button
            {
                Content = AccountRow.Create(found[i], 32), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderThickness = new(0), Padding = new(8, 6, 8, 6), IsTabStop = false, AllowFocusOnInteraction = false,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, found[i].Name + ", @" + found[i].Handle);
            button.Click += (_, _) => Choose(index);
            rows.Children.Add(button);
        }
        Highlight();

        // Direkt unter das "@"; reicht der Platz nicht, darüber.
        var letter = box.GetRectFromCharacterIndex(start, false);
        var origin = box.TransformToVisual(null).TransformPoint(new(letter.X, letter.Y));
        frame.Measure(new(PopupWidth, double.PositiveInfinity));
        var height = frame.DesiredSize.Height;
        var below = origin.Y + letter.Height + 4;
        popup.XamlRoot = root;
        popup.HorizontalOffset = Math.Max(8, Math.Min(origin.X, root.Size.Width - PopupWidth - 8));
        popup.VerticalOffset = below + height <= root.Size.Height - 8 ? below : Math.Max(8, origin.Y - height - 4);
        popup.IsOpen = true;
    }

    private void Highlight()
    {
        for (var i = 0; i < rows.Children.Count; i++)
            ((Button)rows.Children[i]).Background = i == selected
                ? (Brush)Application.Current.Resources["SubtleFillColorSecondaryBrush"] : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    private void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (!popup.IsOpen) return;
        switch (e.Key)
        {
            case VirtualKey.Down: selected = (selected + 1) % found.Count; Highlight(); break;
            case VirtualKey.Up: selected = selected <= 0 ? found.Count - 1 : selected - 1; Highlight(); break;
            case VirtualKey.Enter or VirtualKey.Tab when selected >= 0: Choose(selected); break;
            // Nichts gewählt: die Taste behält ihre normale Bedeutung.
            case VirtualKey.Enter or VirtualKey.Tab: Close(); return;
            case VirtualKey.Escape: Close(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Choose(int index)
    {
        var mention = Typed;
        Close();
        if (mention is not { } typed || index >= found.Count) return;
        if (open is not null) { open(found[index]); return; }
        var (text, caret) = Mentions.Insert(box.Text, typed.Start, found[index].Handle);
        box.Text = text;
        box.SelectionStart = caret;
    }
}

/// <summary>Ein Konto als Zeile: Bild, Name und Handle.</summary>
public static class AccountRow
{
    public static FrameworkElement Create(Profile profile, double size)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new PersonPicture
        {
            Width = size, Height = size, DisplayName = profile.Name,
            ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = (int)size * 2 },
        });
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock { Text = profile.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
        names.Children.Add(new TextBlock
        {
            Text = "@" + profile.Handle, TextTrimming = TextTrimming.CharacterEllipsis, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
        Grid.SetColumn(names, 1);
        row.Children.Add(names);
        return row;
    }
}

