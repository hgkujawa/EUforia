using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Rechte Spalte: das Wetter am gewählten Ort, jetzt und an den nächsten drei Tagen. Anfangs ausgeschaltet.</summary>
public sealed partial class WeatherPanel : UserControl
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer timer;
    private CancellationTokenSource loading = new();
    private WeatherPlace? shown;

    public WeatherPanel()
    {
        Visibility = Visibility.Collapsed;
        timer = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = Interval;
        timer.Tick += async (_, _) => await LoadAsync();
        Loaded += async (_, _) =>
        {
            timer.Start();
            await LoadAsync();
        };
        App.Store.SettingsChanged += () => DispatcherQueue.TryEnqueue(async () => { if (Wanted != shown) await LoadAsync(); });
    }

    private static WeatherPlace? Wanted => App.Store.Settings.ShowWeather ? App.Store.Settings.WeatherPlace : null;

    private async Task LoadAsync()
    {
        loading.Cancel();
        loading = new();
        var ct = loading.Token;
        if (Wanted != shown) Visibility = Visibility.Collapsed;
        shown = Wanted;
        if (shown is not { } place) return;
        try
        {
            var weather = await WeatherSource.LoadAsync(place, ct);
            if (!ct.IsCancellationRequested) Show(place, weather);
        }
        // Ohne Netz bleibt das zuletzt geladene Wetter stehen.
        catch { }
    }

    private void Show(WeatherPlace place, Weather weather)
    {
        var (card, list) = TrendsPanel.Section(place.Name);
        var now = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Margin = new(16, 0, 16, 8) };
        now.Children.Add(Text(Weather.Symbol(weather.Code, weather.IsDay), 32));
        now.Children.Add(Text(Weather.Degrees(weather.Temperature), 28));
        var state = Text(Texts.WeatherState(weather.Code), 14);
        state.TextWrapping = TextWrapping.Wrap;
        state.MaxWidth = 140;
        now.Children.Add(state);
        AutomationProperties.SetName(now, $"{Weather.Degrees(weather.Temperature)}, {state.Text}");
        list.Children.Add(now);

        var days = new Grid { Margin = new(16, 0, 16, 8) };
        foreach (var (day, i) in weather.Days.Skip(1).Take(3).Select((d, i) => (d, i)))
        {
            days.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
            var cell = new StackPanel { Spacing = 2 };
            cell.Children.Add(Small(day.Date.ToString("ddd", Texts.Culture)));
            cell.Children.Add(Text(Weather.Symbol(day.Code), 20));
            var range = Small($"{Weather.Degrees(day.Max)} / {Weather.Degrees(day.Min)}");
            cell.Children.Add(range);
            AutomationProperties.SetName(cell, $"{day.Date.ToString("dddd", Texts.Culture)}: {Texts.WeatherState(day.Code)}, {range.Text}");
            Grid.SetColumn(cell, i);
            days.Children.Add(cell);
        }
        list.Children.Add(days);

        // Die Lizenz der Daten (CC BY 4.0) verlangt die Quelle mit Link.
        var source = Small("");
        source.Margin = new(16, 0, 16, 4);
        var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None, Foreground = source.Foreground };
        link.Inlines.Add(new Run { Text = Texts.WeatherSource });
        link.Click += async (_, _) => await App.OpenAsync(new("https://open-meteo.com/"));
        source.Inlines.Add(link);
        list.Children.Add(source);
        Content = card;
        Visibility = Visibility.Visible;
    }

    private static TextBlock Text(string text, double size) => new() { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    private static TextBlock Small(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
