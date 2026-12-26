using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Die Vorhersage für den gewählten Ort: die nächsten 24 Stunden und eine Woche.</summary>
public sealed partial class WeatherView : Page
{
    private readonly CancellationTokenSource loading = new();

    public WeatherView() => InitializeComponent();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => loading.Cancel();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        if (e.Parameter is not WeatherPlace place) return;
        Entries.Children.Clear();
        Entries.Children.Add(new ProgressRing { Margin = new(24) });
        try
        {
            var weather = await WeatherSource.LoadAsync(place, loading.Token);
            if (!loading.IsCancellationRequested) Show(place, weather);
        }
        catch (Exception) when (loading.IsCancellationRequested) { }
        catch (Exception ex)
        {
            Entries.Children.Clear();
            Entries.Children.Add(new InfoBar { IsOpen = true, IsClosable = false, Severity = InfoBarSeverity.Error, Message = App.Describe(ex) });
        }
    }

    private void Show(WeatherPlace place, Weather weather)
    {
        Entries.Children.Clear();
        Entries.Children.Add(new TextBlock { Text = place.ToString(), Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"], TextWrapping = TextWrapping.Wrap });
        Entries.Children.Add(WeatherPanel.Now(weather, 48, 40));

        // Alle drei Stunden, so passt ein ganzer Tag nebeneinander.
        var hours = new Grid();
        foreach (var hour in weather.Hours.Where((_, i) => i % 3 == 0).Take(8))
        {
            var time = hour.Time.ToString("H:mm", Texts.Culture);
            var cell = new StackPanel { Spacing = 4 };
            cell.Children.Add(Center(WeatherPanel.Small(time)));
            cell.Children.Add(Center(WeatherPanel.Text(Weather.Symbol(hour.Code, hour.IsDay), 24)));
            cell.Children.Add(Center(WeatherPanel.Text(Weather.Degrees(hour.Temperature), 16)));
            cell.Children.Add(Center(WeatherPanel.Small($"{hour.Rain} %")));
            AutomationProperties.SetName(cell, $"{time}: {Texts.WeatherState(hour.Code)}, {Weather.Degrees(hour.Temperature)}, {Texts.RainChance} {hour.Rain} %");
            Grid.SetColumn(cell, hours.ColumnDefinitions.Count);
            hours.ColumnDefinitions.Add(new());
            hours.Children.Add(cell);
        }
        Entries.Children.Add(Card(Texts.Next24Hours, hours));

        var days = new StackPanel { Spacing = 12 };
        var today = weather.Days.Count > 0 ? weather.Days[0].Date : default;
        foreach (var day in weather.Days)
        {
            var row = new Grid { ColumnSpacing = 12 };
            foreach (var width in new GridLength[] { new(104), new(32), new(1, GridUnitType.Star), new(104) }) row.ColumnDefinitions.Add(new() { Width = width });
            var name = day.Date == today ? Texts.Today : day.Date.ToString("dddd", Texts.Culture);
            var date = new StackPanel { Children = { WeatherPanel.Text(name, 14), WeatherPanel.Small(day.Date.ToString("M", Texts.Culture)) } };
            var detail = $"{Texts.RainChance} {day.Rain} % · {Texts.Wind} {Math.Round(day.Wind)} km/h";
            var state = new StackPanel { Children = { WeatherPanel.Text(Texts.WeatherState(day.Code), 14), WeatherPanel.Small(detail) } };
            var range = WeatherPanel.Text($"{Weather.Degrees(day.Max)} / {Weather.Degrees(day.Min)}", 16);
            range.HorizontalAlignment = HorizontalAlignment.Right;
            var column = 0;
            foreach (var part in new FrameworkElement[] { date, WeatherPanel.Text(Weather.Symbol(day.Code), 24), state, range })
            {
                Grid.SetColumn(part, column++);
                row.Children.Add(part);
            }
            AutomationProperties.SetName(row, $"{name}: {Texts.WeatherState(day.Code)}, {range.Text}, {detail}");
            days.Children.Add(row);
        }
        Entries.Children.Add(Card(Texts.NextDays, days));
        Entries.Children.Add(WeatherPanel.Credit());
    }

    private static TextBlock Center(TextBlock text) { text.HorizontalAlignment = HorizontalAlignment.Center; return text; }

    private static Border Card(string title, UIElement content) => new()
    {
        CornerRadius = new(8), Padding = new(16, 12, 16, 16), BorderThickness = new(1),
        Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"], BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
        Child = new StackPanel { Spacing = 12, Children = { new TextBlock { Text = title, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"] }, content } },
    };
}
