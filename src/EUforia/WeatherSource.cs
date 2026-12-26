using System.Globalization;
using System.Text.Json;
using EUforia.Core;

namespace EUforia;

/// <summary>Wetter und Ortssuche von Open-Meteo: ohne Schlüssel und Anmeldung, für kostenlose Programme ohne Werbung frei.</summary>
internal static class WeatherSource
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10), DefaultRequestHeaders = { { "User-Agent", "EUforia" } } };

    public static async Task<IReadOnlyList<WeatherPlace>> SearchAsync(string name, CancellationToken ct)
    {
        using var json = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://geocoding-api.open-meteo.com/v1/search?count=6&format=json&language={Texts.Culture.TwoLetterISOLanguageName}&name={Uri.EscapeDataString(name)}", ct));
        return WeatherPlace.Parse(json.RootElement);
    }

    public static async Task<Weather> LoadAsync(WeatherPlace place, CancellationToken ct)
    {
        // Zwei Stellen sind etwa ein Kilometer, genauer muss es niemand wissen.
        static string Round(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        using var json = JsonDocument.Parse(await Http.GetStringAsync(
            $"https://api.open-meteo.com/v1/forecast?latitude={Round(place.Latitude)}&longitude={Round(place.Longitude)}&current=temperature_2m,weather_code,is_day"
            + "&hourly=temperature_2m,weather_code,precipitation_probability,is_day&forecast_hours=24"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,wind_speed_10m_max&timezone=auto&forecast_days=8", ct));
        return Weather.Parse(json.RootElement);
    }
}
