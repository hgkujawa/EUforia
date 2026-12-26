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
        var days = new Grid();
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
        // Ein Klick öffnet die ganze Vorhersage.
        var open = new Button
        {
            Content = new StackPanel { Spacing = 8, Children = { Now(weather, 32, 28), days } }, Padding = new(16, 0, 16, 8), BorderThickness = new(0), CornerRadius = new(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(open, $"{Texts.OpenForecast}: {place.Name}, {Weather.Degrees(weather.Temperature)}, {Texts.WeatherState(weather.Code)}");
        ToolTipService.SetToolTip(open, Texts.OpenForecast);
        open.Click += (_, _) => App.ShowWeather(place);
        list.Children.Add(open);
        var source = Credit();
        source.Margin = new(16, 0, 16, 4);
        list.Children.Add(source);
        Content = card;
        Visibility = Visibility.Visible;
    }

    internal static StackPanel Now(Weather weather, double symbolSize, double size)
    {
        var now = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        now.Children.Add(Text(Weather.Symbol(weather.Code, weather.IsDay), symbolSize));
        now.Children.Add(Text(Weather.Degrees(weather.Temperature), size));
        var state = Text(Texts.WeatherState(weather.Code), 14);
        state.TextWrapping = TextWrapping.Wrap;
        state.MaxWidth = 140;
        now.Children.Add(state);
        AutomationProperties.SetName(now, $"{Weather.Degrees(weather.Temperature)}, {state.Text}");
        return now;
    }

    /// <summary>Die Lizenz der Daten (CC BY 4.0) verlangt die Quelle mit Link.</summary>
    internal static TextBlock Credit()
    {
        var source = Small("");
        var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None, Foreground = source.Foreground };
        link.Inlines.Add(new Run { Text = Texts.WeatherSource });
        link.Click += async (_, _) => await App.OpenAsync(new("https://open-meteo.com/"));
        source.Inlines.Add(link);
        return source;
    }

    internal static TextBlock Text(string text, double size) => new() { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center };

    internal static TextBlock Small(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
    };
}
