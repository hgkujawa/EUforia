using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Zeigt fremde Texte an und nimmt für Flaggen die mitgelieferte Schrift.</summary>
public static class FlagText
{
    private static readonly FontFamily FlagFont = new("ms-appx:///Assets/Twemoji.Mozilla.ttf#Twemoji Mozilla");

    /// <summary>
    /// Die Schrift für die Auswahl der Emojis. Die von Windows hat keine Flaggen und braucht beim Zeichnen
    /// sehr viel mehr Speicher, bei den Tieren kurzzeitig über 3 GB.
    /// </summary>
    public static FontFamily EmojiFont(string emoji) => Dark.Contains(emoji.Replace("\uFE0F", "", StringComparison.Ordinal)) ? WindowsFont : FlagFont;

    private static readonly FontFamily WindowsFont = new("Segoe UI Emoji");

    // In der mitgelieferten Schrift fast schwarz und auf dunklem Grund kaum zu sehen.
    private static readonly HashSet<string> Dark = ["✖", "➕", "➖", "➗", "🟰", "✔", "©", "®", "™", "〰", "➰", "➿", "💲", "💱", "🔙", "🔚", "🔛", "🔜", "🔝",
        "⚫", "⬛", "◼", "◾", "▪", "🖤", "🕳", "🎵", "🎶", "🎼", "✴", "🕷", "🕸", "👣", "🐾", "🥷", "🐈‍⬛", "🐦‍⬛", "🗯", "🏴"];

    /// <summary>Zeigt Flaggen auch beim Schreiben. Ein Textfeld hat nur eine Schrift für alles, deshalb nur, solange eine darin steht.</summary>
    public static void ShowFlags(this TextBox box)
    {
        var usual = box.FontFamily;
        var hasFlag = false;
        box.TextChanged += (_, _) =>
        {
            if (Flags.Split(box.Text).Any(p => p.IsFlag) == hasFlag) return;
            hasFlag = !hasFlag;
            box.FontFamily = hasFlag ? new(usual.Source + ", " + FlagFont.Source) : usual;
        };
    }

    public static void ShowText(this TextBlock block, string text)
    {
        block.Inlines.Clear();
        block.Inlines.AddText(text);
    }

    public static void AddText(this InlineCollection inlines, string text, Action<Run>? format = null)
    {
        foreach (var (part, isFlag) in Flags.Split(text))
        {
            var run = new Run { Text = part };
            format?.Invoke(run);
            if (isFlag) run.FontFamily = FlagFont;
            inlines.Add(run);
        }
    }
}
