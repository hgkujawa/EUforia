using System.Globalization;
using System.Text.Json;

namespace EUforia.Core;

/// <summary>Ein Ort für das Wetter, von Hand gesucht; den Standort des Computers fragt die App nicht ab.</summary>
public sealed record WeatherPlace(string Name, string Region, double Latitude, double Longitude)
{
    public override string ToString() => Region.Length == 0 ? Name : $"{Name}, {Region}";

    /// <summary>Liest die Treffer der Ortssuche von Open-Meteo.</summary>
    public static IReadOnlyList<WeatherPlace> Parse(JsonElement root)
    {
        if (!root.TryGetProperty("results", out var results)) return [];
        var places = new List<WeatherPlace>();
        foreach (var place in results.EnumerateArray())
        {
            string Text(string key) => place.TryGetProperty(key, out var value) ? value.GetString() ?? "" : "";
            var name = Text("name");
            // Bei Hamburg wäre das Bundesland Hamburg nur eine Wiederholung.
            var region = string.Join(", ", new[] { Text("admin1"), Text("country") }.Where(t => t.Length > 0 && !t.EndsWith(name, StringComparison.Ordinal)));
            places.Add(new(name, region, place.GetProperty("latitude").GetDouble(), place.GetProperty("longitude").GetDouble()));
        }
        return places;
    }
}

/// <param name="Rain">Wahrscheinlichkeit für Niederschlag in Prozent.</param>
/// <param name="Wind">Stärkster Wind des Tages in km/h.</param>
public sealed record WeatherDay(DateOnly Date, int Code, double Max, double Min, int Rain, double Wind);

/// <param name="Time">Ortszeit am gewählten Ort.</param>
public sealed record WeatherHour(DateTime Time, int Code, double Temperature, int Rain, bool IsDay);

/// <summary>Das Wetter jetzt und an den nächsten Tagen.</summary>
public sealed record Weather(double Temperature, int Code, bool IsDay, IReadOnlyList<WeatherHour> Hours, IReadOnlyList<WeatherDay> Days)
{
    public static Weather Parse(JsonElement root)
    {
        var now = root.GetProperty("current");
        var daily = root.GetProperty("daily");
        // Für weit entfernte Tage fehlen manche Werte und stehen als null da.
        static double Number(JsonElement values, string key, int i) => values.GetProperty(key)[i] is { ValueKind: JsonValueKind.Number } value ? value.GetDouble() : 0;
        var hourly = root.GetProperty("hourly");
        var hours = new List<WeatherHour>();
        for (var i = 0; i < hourly.GetProperty("time").GetArrayLength(); i++)
            hours.Add(new(DateTime.ParseExact(hourly.GetProperty("time")[i].GetString()!, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture), (int)Number(hourly, "weather_code", i),
                Number(hourly, "temperature_2m", i), (int)Number(hourly, "precipitation_probability", i), Number(hourly, "is_day", i) == 1));
        var days = new List<WeatherDay>();
        for (var i = 0; i < daily.GetProperty("time").GetArrayLength(); i++)
            days.Add(new(DateOnly.ParseExact(daily.GetProperty("time")[i].GetString()!, "yyyy-MM-dd", CultureInfo.InvariantCulture),
                (int)Number(daily, "weather_code", i), Number(daily, "temperature_2m_max", i), Number(daily, "temperature_2m_min", i),
                (int)Number(daily, "precipitation_probability_max", i), Number(daily, "wind_speed_10m_max", i)));
        return new(now.GetProperty("temperature_2m").GetDouble(), now.GetProperty("weather_code").GetInt32(), now.GetProperty("is_day").GetInt32() == 1, hours, days);
    }

    /// <summary>Ganze Grad, ohne "-0".</summary>
    public static string Degrees(double value) => ((int)Math.Round(value, MidpointRounding.AwayFromZero)).ToString(CultureInfo.InvariantCulture).Replace('-', '\u2212') + "°";

    /// <summary>Zeichen für die Wetterlage nach der WMO-Tabelle.</summary>
    public static string Symbol(int code, bool day = true) => code switch
    {
        0 => day ? "☀️" : "🌙",
        1 => day ? "🌤️" : "🌙",
        2 => day ? "⛅" : "☁️",
        3 => "☁️",
        45 or 48 => "🌫️",
        >= 51 and <= 67 => "🌧️",
        >= 71 and <= 77 or 85 or 86 => "🌨️",
        >= 80 and <= 82 => day ? "🌦️" : "🌧️",
        >= 95 => "⛈️",
        _ => "☁️",
    };
}
