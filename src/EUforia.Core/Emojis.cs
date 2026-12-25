using System.Globalization;
using System.Text;

namespace EUforia.Core;

/// <summary>Erkennt Texte, die nur aus Emojis bestehen. Sie erscheinen größer, wie bei Bluesky und mu.</summary>
public static class Emojis
{
    /// <summary>Schriftgröße für einen Text nur aus Emojis, bis drei besonders groß; null, wenn noch etwas anderes darin steht.</summary>
    public static double? FontSize(string text) => CountOnly(text) switch { 0 => null, <= 3 => 48, _ => 28 };

    /// <summary>Zahl der Emojis, 0, wenn der Text leer ist oder etwas anderes enthält. Leerzeichen und Zeilenwechsel zählen nicht.</summary>
    public static int CountOnly(string text)
    {
        var count = 0;
        var parts = StringInfo.GetTextElementEnumerator(text);
        while (parts.MoveNext())
        {
            var part = parts.GetTextElement();
            if (string.IsNullOrWhiteSpace(part)) continue;
            if (!IsEmoji(part)) return 0;
            count++;
        }
        return count;
    }

    private static bool IsEmoji(string part)
    {
        // U+FE0F verlangt die bunte Darstellung (❤️), U+20E3 macht aus einer Ziffer eine Taste (1️⃣).
        if (part.Length > 1 && (part.Contains('\uFE0F') || part.Contains('\u20E3'))) return true;
        // U+FE0E verlangt dagegen die Darstellung als Schriftzeichen.
        if (part.Contains('\uFE0E')) return false;
        return Rune.GetRuneAt(part, 0).Value is (>= 0x1F1E6 and <= 0x1F1FF) or (>= 0x1F300 and <= 0x1FAFF) or 0x1F004 or 0x1F0CF or 0x1F18E
            or (>= 0x1F191 and <= 0x1F19A) or (>= 0x1F201 and <= 0x1F251) or (>= 0x2600 and <= 0x27BF)
            or 0x231A or 0x231B or (>= 0x23E9 and <= 0x23F3) or 0x25FD or 0x25FE or 0x2B1B or 0x2B1C or 0x2B50 or 0x2B55;
    }
}
