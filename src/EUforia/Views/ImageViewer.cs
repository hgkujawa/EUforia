using EUforia.Core;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>
/// Bilder eines Beitrags groß über der ganzen App. Pfeile blättern, Mausrad mit Strg und Ziehen mit zwei Fingern vergrößern,
/// Esc oder das Kreuz schließen.
/// </summary>
public sealed partial class ImageViewer : Grid
{
    private readonly FlipView flip = new() { Background = new SolidColorBrush(Colors.Transparent) };
    private readonly TextBlock counter = White(14);
    private readonly TextBlock alt = White(14);
    private readonly Button close;
    private IReadOnlyList<PostImage> images = [];

    public ImageViewer()
    {
        Background = new SolidColorBrush(Windows.UI.Color.FromArgb(0xF0, 0, 0, 0));
        Visibility = Visibility.Collapsed;
        RowDefinitions.Add(new() { Height = GridLength.Auto });
        RowDefinitions.Add(new());
        RowDefinitions.Add(new() { Height = GridLength.Auto });

        var top = new Grid { Padding = new(16, 8, 8, 8) };
        counter.VerticalAlignment = VerticalAlignment.Center;
        top.Children.Add(counter);
        close = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush(Colors.Transparent), BorderThickness = new(0),
            Padding = new(10), Content = new FontIcon { Glyph = "\uE711", FontSize = 18, Foreground = new SolidColorBrush(Colors.White) },
        };
        AutomationProperties.SetName(close, Texts.Close);
        ToolTipService.SetToolTip(close, Texts.CloseHint);
        close.Click += (_, _) => Close();
        top.Children.Add(close);
        Children.Add(top);

        SetRow(flip, 1);
        flip.SelectionChanged += (_, _) => ShowCaption();
        Children.Add(flip);

        alt.TextWrapping = TextWrapping.Wrap;
        alt.MaxWidth = 800;
        alt.HorizontalAlignment = HorizontalAlignment.Center;
        alt.Margin = new(16, 8, 16, 16);
        alt.IsTextSelectionEnabled = true;
        SetRow(alt, 2);
        Children.Add(alt);

        KeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            Close();
        };
    }

    public bool IsOpen => Visibility == Visibility.Visible;

    public void Show(IReadOnlyList<PostImage> shown, int index)
    {
        images = shown;
        flip.Items.Clear();
        foreach (var image in shown) flip.Items.Add(Page(image));
        flip.SelectedIndex = Math.Clamp(index, 0, shown.Count - 1);
        ShowCaption();
        Visibility = Visibility.Visible;
        DispatcherQueue.TryEnqueue(() => close.Focus(FocusState.Programmatic));
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
        flip.Items.Clear();
    }

    // Erst das schon geladene Vorschaubild, dann das volle Bild, sobald es da ist.
    private static ScrollViewer Page(PostImage image)
    {
        var picture = new Image { Source = new BitmapImage(image.Thumb), Stretch = Stretch.Uniform };
        AutomationProperties.SetName(picture, image.Alt.Length > 0 ? image.Alt : Texts.ImageWithoutDescription);
        var full = new BitmapImage(image.Fullsize);
        full.ImageOpened += (_, _) => picture.Source = full;
        // Ein unsichtbares Bild, damit das volle Bild auch lädt, bevor es angezeigt wird.
        var loader = new Image { Source = full, Width = 1, Height = 1, Opacity = 0 };
        var page = new ScrollViewer
        {
            ZoomMode = ZoomMode.Enabled, MinZoomFactor = 1, MaxZoomFactor = 6,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Auto, VerticalScrollMode = ScrollMode.Auto,
        };
        var holder = new Grid { Children = { loader, picture } };
        page.Content = holder;
        page.SizeChanged += (_, e) =>
        {
            holder.Width = picture.MaxWidth = e.NewSize.Width;
            holder.Height = picture.MaxHeight = e.NewSize.Height;
        };
        return page;
    }

    private void ShowCaption()
    {
        var index = Math.Max(flip.SelectedIndex, 0);
        counter.Text = images.Count > 1 ? $"{index + 1} / {images.Count}" : "";
        alt.Text = index < images.Count ? images[index].Alt : "";
        alt.Visibility = alt.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private static TextBlock White(double size) => new() { FontSize = size, Foreground = new SolidColorBrush(Colors.White) };
}
