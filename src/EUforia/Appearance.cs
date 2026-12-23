using EUforia.Core;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.UI;

namespace EUforia;

/// <summary>Helles oder dunkles Design und Akzentfarbe, beides wahlweise wie in Windows.</summary>
public static class Appearance
{
    public sealed record Accent(string Hex, string Name);

    public static IReadOnlyList<Accent> Accents { get; } =
    [
        new("#003399", Texts.AccentEuBlue),
        new("#0067C0", Texts.AccentBlue),
        new("#00838F", Texts.AccentTeal),
        new("#2E7D32", Texts.AccentGreen),
        new("#B8860B", Texts.AccentGold),
        new("#E65100", Texts.AccentOrange),
        new("#C62828", Texts.AccentRed),
        new("#C2185B", Texts.AccentPink),
        new("#6B4FBB", Texts.AccentViolet),
    ];

    private static readonly string[] Keys =
    [
        "SystemAccentColor", "SystemAccentColorLight1", "SystemAccentColorLight2", "SystemAccentColorLight3",
        "SystemAccentColorDark1", "SystemAccentColorDark2", "SystemAccentColorDark3",
    ];

    public static void ApplyAccent(ResourceDictionary resources, string? hex)
    {
        if (hex is null || Parse(hex) is not { } color) return;
        // Hellere Stufen nutzt das dunkle Design für Text und Flächen, dunklere das helle.
        Color[] shades = [color, Mix(color, 255, 0.3), Mix(color, 255, 0.5), Mix(color, 255, 0.7), Mix(color, 0, 0.2), Mix(color, 0, 0.4), Mix(color, 0, 0.6)];
        for (var i = 0; i < Keys.Length; i++) resources[Keys[i]] = shades[i];
    }

    /// <summary>Wie das dunkle Design, aber mit rein schwarzem Hintergrund.</summary>
    public const string Black = "black";

    // Flächen, die den Fensterhintergrund fortsetzen. Karten, Menüs und Hinweise bleiben dunkelgrau, damit sie sich abheben.
    public static void ApplyBlack(ResourceDictionary resources)
    {
        resources["SolidBackgroundFillColorBase"] = Microsoft.UI.Colors.Black;
        resources["SolidBackgroundFillColorBaseBrush"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
    }

    public static void ApplyTitleBar(Window window, AppSettings settings) =>
        window.AppWindow.TitleBar.PreferredTheme = settings.Theme switch
        {
            "light" => TitleBarTheme.Light, "dark" or Black => TitleBarTheme.Dark, _ => TitleBarTheme.UseDefaultAppMode,
        };

    public static Color? Parse(string hex) =>
        hex is ['#', _, _, _, _, _, _] && int.TryParse(hex[1..], System.Globalization.NumberStyles.HexNumber, null, out var value)
            ? Color.FromArgb(255, (byte)(value >> 16), (byte)(value >> 8), (byte)value)
            : null;

    private static Color Mix(Color color, byte with, double amount) => Color.FromArgb(255,
        (byte)(color.R + (with - color.R) * amount), (byte)(color.G + (with - color.G) * amount), (byte)(color.B + (with - color.B) * amount));
}
