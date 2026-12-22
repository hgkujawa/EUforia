namespace EUforia.Core;

/// <summary>Erkennt eine Erwähnung, die gerade getippt wird, und setzt das gewählte Handle ein.</summary>
public static class Mentions
{
    /// <summary>
    /// Die angefangene Erwähnung direkt vor der Schreibmarke: wo das "@" steht und was danach schon da ist.
    /// Null, wenn dort keine steht oder weniger als zwei Zeichen getippt sind. E-Mail-Adressen zählen nicht.
    /// </summary>
    public static (int Start, string Query)? At(string text, int caret)
    {
        if (caret < 0 || caret > text.Length) return null;
        var start = caret - 1;
        while (start >= 0 && (char.IsLetterOrDigit(text[start]) || text[start] is '.' or '-' or '_')) start--;
        if (start < 0 || text[start] != '@') return null;
        if (start > 0 && !char.IsWhiteSpace(text[start - 1]) && text[start - 1] != '(') return null;
        var query = text[(start + 1)..caret];
        return query.Length < 2 ? null : (start, query);
    }

    /// <summary>Ersetzt die angefangene Erwähnung samt dem Rest des Wortes durch das Handle und ein Leerzeichen.</summary>
    public static (string Text, int Caret) Insert(string text, int start, string handle)
    {
        var end = start + 1;
        while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '.' or '-' or '_')) end++;
        var rest = text[end..];
        var mention = "@" + handle;
        // Ein schon vorhandenes Leerzeichen nicht verdoppeln.
        if (!rest.StartsWith(' ')) mention += " ";
        var caret = start + mention.Length + (rest.StartsWith(' ') ? 1 : 0);
        return (text[..start] + mention + rest, caret);
    }
}
