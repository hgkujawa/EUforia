using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Was in der rechten Spalte steht, in derselben Reihenfolge wie dort. Die Suche ist immer da.</summary>
public sealed partial class ColumnSettingsView : Page
{
    private CancellationTokenSource searching = new();

    public ColumnSettingsView()
    {
        InitializeComponent();
        var place = PlaceBox();
        void ShowPlace() => place.Visibility = App.Store.Settings.ShowWeather ? Visibility.Visible : Visibility.Collapsed;
        Add(Texts.Weather, s => s.ShowWeather, (s, on) => s with { ShowWeather = on }, Texts.ShowWeatherHint, ShowPlace);
        Entries.Children.Add(place);
        ShowPlace();
        Add(Texts.News, s => s.ShowNews, (s, on) => s with { ShowNews = on }, Texts.ShowNewsHint);
        Add(Texts.Topics, s => s.ShowTopics, (s, on) => s with { ShowTopics = on }, Texts.ShowTopicsHint);
        Add(Texts.PopularTags, s => s.ShowTags, (s, on) => s with { ShowTags = on }, Texts.TrendsNote);
        Add(Texts.ActiveAccounts, s => s.ShowActiveAccounts, (s, on) => s with { ShowActiveAccounts = on }, Texts.TrendsNote);
    }

    private void Add(string title, Func<AppSettings, bool> get, Func<AppSettings, bool, AppSettings> set, string hint, Action? changed = null)
    {
        var toggle = new ToggleSwitch { Header = title, IsOn = get(App.Store.Settings), OnContent = Texts.On, OffContent = Texts.Off, Margin = new(12, 12, 12, 0) };
        toggle.Toggled += (_, _) =>
        {
            App.Store.SaveSettings(set(App.Store.Settings, toggle.IsOn));
            changed?.Invoke();
        };
        Entries.Children.Add(toggle);
        Entries.Children.Add(new TextBlock
        {
            Text = hint, TextWrapping = TextWrapping.Wrap, Margin = new(12, 0, 12, 12),
            Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
        });
    }

    private AutoSuggestBox PlaceBox()
    {
        var box = new AutoSuggestBox
        {
            Header = Texts.WeatherPlace, PlaceholderText = Texts.WeatherPlaceHint, QueryIcon = new SymbolIcon(Symbol.Find), Text = App.Store.Settings.WeatherPlace?.ToString() ?? "",
            Width = 320, HorizontalAlignment = HorizontalAlignment.Left, Margin = new(12, 0, 12, 12),
        };
        AutomationProperties.SetName(box, Texts.WeatherPlace);
        box.TextChanged += async (_, e) =>
        {
            if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
            await SearchAsync(300);
        };
        box.QuerySubmitted += async (_, e) =>
        {
            // Eingabetaste ohne Auswahl: der erste Treffer.
            if (e.ChosenSuggestion is WeatherPlace chosen) Choose(chosen);
            else if (await SearchAsync(0) is [var first, ..]) Choose(first);
        };
        return box;

        void Choose(WeatherPlace chosen)
        {
            searching.Cancel();
            App.Store.SaveSettings(App.Store.Settings with { WeatherPlace = chosen });
            box.ItemsSource = null;
            box.IsSuggestionListOpen = false;
            box.Text = chosen.ToString();
        }

        async Task<IReadOnlyList<WeatherPlace>> SearchAsync(int wait)
        {
            searching.Cancel();
            searching = new();
            var ct = searching.Token;
            var text = box.Text.Trim();
            if (text.Length < 2) { box.ItemsSource = null; return []; }
            try
            {
                await Task.Delay(wait, ct);
                var found = await WeatherSource.SearchAsync(text, ct);
                if (ct.IsCancellationRequested) return [];
                box.ItemsSource = found.Count > 0 ? found : new[] { Texts.NoPlaceFound };
                return found;
            }
            catch (Exception) when (ct.IsCancellationRequested) { return []; }
            catch (Exception ex) { App.ShowError(ex); return []; }
        }
    }
}
