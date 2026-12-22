using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Suche bei KLIPY, wie in Bluesky. Ohne Suchbegriff zeigt sie beliebte GIFs.</summary>
public static class GifPicker
{
    private static readonly string? Key = ReadKey();

    public static bool Available => Key is not null;

    private static string? ReadKey()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "klipy.key");
            return File.Exists(path) && File.ReadAllText(path).Trim() is { Length: > 10 } key ? key : null;
        }
        catch (Exception) { return null; }
    }

    public static async Task<GifItem?> ShowAsync(FrameworkElement owner)
    {
        if (Key is null || owner.XamlRoot is null) return null;
        GifItem? chosen = null;
        var box = new TextBox { PlaceholderText = Texts.GifSearch };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(box, Texts.GifSearch);
        var grid = new GridView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, Height = 420 };
        var status = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Margin = new(0, 8, 0, 0) };
        var more = new Button { Content = Texts.LoadMore, HorizontalAlignment = HorizontalAlignment.Center, Visibility = Visibility.Collapsed };
        var panel = new StackPanel { Spacing = 8, Width = 560 };
        panel.Children.Add(box);
        panel.Children.Add(status);
        panel.Children.Add(grid);
        panel.Children.Add(more);
        panel.Children.Add(new TextBlock
        {
            Text = Texts.GifsByKlipy, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"],
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorTertiaryBrush"],
        });
        var dialog = new ContentDialog
        {
            XamlRoot = owner.XamlRoot, RequestedTheme = owner.ActualTheme, Title = Texts.AddGif, Content = panel, CloseButtonText = Texts.Cancel,
        };

        var page = 1;
        string? query = null;
        CancellationTokenSource? load = null;
        var locale = Texts.Culture.Name.Split('-').Last().ToLowerInvariant();

        async Task LoadAsync(bool append)
        {
            load?.Cancel();
            var current = load = new CancellationTokenSource();
            if (!append) { page = 1; grid.Items.Clear(); }
            more.Visibility = status.Visibility = Visibility.Collapsed;
            try
            {
                var (items, hasNext) = await GifSearch.SearchAsync(Key, query, page, locale, current.Token);
                if (current.IsCancellationRequested) return;
                foreach (var item in items)
                {
                    var image = new Image
                    {
                        Width = 128, Height = 128, Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill,
                        Source = new BitmapImage(new Uri(item.PreviewUrl)) { DecodePixelWidth = 128 }, Tag = item,
                    };
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(image, item.Title);
                    ToolTipService.SetToolTip(image, item.Title);
                    grid.Items.Add(image);
                }
                if (grid.Items.Count == 0) { status.Text = Texts.NoGifs; status.Visibility = Visibility.Visible; }
                more.Visibility = hasNext ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception) when (current.IsCancellationRequested) { }
            catch (Exception ex)
            {
                status.Text = App.Describe(ex);
                status.Visibility = Visibility.Visible;
            }
        }

        grid.ItemClick += (_, args) =>
        {
            if (args.ClickedItem is Image { Tag: GifItem item }) { chosen = item; dialog.Hide(); }
        };
        more.Click += async (_, _) => { page++; await LoadAsync(true); };
        var typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        typing.Tick += async (_, _) =>
        {
            typing.Stop();
            query = box.Text.Trim();
            await LoadAsync(false);
        };
        box.TextChanged += (_, _) => { typing.Stop(); typing.Start(); };
        dialog.Opened += async (_, _) => { box.Focus(FocusState.Programmatic); await LoadAsync(false); };
        dialog.Closed += (_, _) => { typing.Stop(); load?.Cancel(); };

        await dialog.ShowAsync();
        return chosen;
    }
}
