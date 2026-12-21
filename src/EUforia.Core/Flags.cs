using System.Text.RegularExpressions;

namespace EUforia.Core;

/// <summary>Findet Flaggen-Emojis. Die Emoji-Schrift von Windows enthält keine und zeigt nur Kürzel wie "PL".</summary>
public static partial class Flags
{
    // Länder: zwei Regionalbuchstaben. England, Schottland und Wales: schwarze Flagge mit unsichtbaren Zusätzen.
    [GeneratedRegex(@"(?:(?:\uD83C[\uDDE6-\uDDFF]){2}|\uD83C\uDFF4(?:\uDB40[\uDC30-\uDC39\uDC61-\uDC7A])+\uDB40\uDC7F)+")]
    private static partial Regex Pattern { get; }

    public static IEnumerable<(string Text, bool IsFlag)> Split(string text)
    {
        var position = 0;
        foreach (Match match in Pattern.Matches(text))
        {
            if (match.Index > position) yield return (text[position..match.Index], false);
            yield return (match.Value, true);
            position = match.Index + match.Length;
        }
        if (position < text.Length) yield return (text[position..], false);
    }
}
