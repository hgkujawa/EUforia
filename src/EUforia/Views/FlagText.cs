using EUforia.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;

namespace EUforia.Views;

/// <summary>Zeigt fremde Texte an und nimmt für Flaggen die mitgelieferte Schrift.</summary>
public static class FlagText
{
    private static readonly FontFamily FlagFont = new("ms-appx:///Assets/Twemoji.Mozilla.ttf#Twemoji Mozilla");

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
