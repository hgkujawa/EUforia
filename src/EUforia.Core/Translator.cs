namespace EUforia.Core;

/// <summary>Übersetzen im Browser bei DeepL: Die Adresse enthält den Text, die App selbst schickt nichts dorthin.</summary>
public static class Translator
{
    // Ohne Anmeldung nimmt DeepL nur kurze Texte an.
    public const int MaxLength = 1500;

    /// <summary>Wahr, wenn der Beitrag Text in einer anderen Sprache als der der App hat. Ohne Angabe der Sprache ist das nicht bekannt.</summary>
    public static bool IsForeign(Post post) => HasText(post) && post.Languages.Count > 0 && !post.Languages.Any(l => Same(l, Texts.Language));

    /// <summary>Wahr, wenn es außer Links, Erwähnungen, Hashtags und Emojis etwas zu übersetzen gibt.</summary>
    public static bool HasText(Post post) => post.FullText.Any(t => t is { Link: null, MentionedDid: null, Tag: null } && t.Text.Any(char.IsLetter));

    public static Uri ToDeepL(Post post)
    {
        var text = string.Concat(post.FullText.Select(t => t.Text)).Trim();
        if (text.Length > MaxLength)
        {
            // Kein halbes Emoji am Ende.
            var end = char.IsHighSurrogate(text[MaxLength - 2]) ? MaxLength - 2 : MaxLength - 1;
            text = text[..end] + "…";
        }
        // "auto" versteht die Seite nicht. Mit einer falschen Sprache erkennt sie die richtige selbst.
        var from = post.Languages.Select(Code).FirstOrDefault(PostLanguages.Names.ContainsKey) ?? "en";
        // Schrägstrich, Strich und umgekehrter Schrägstrich trennen dort Teile der Adresse.
        var escaped = text.Replace(@"\", @"\\").Replace("/", @"\/").Replace("|", @"\|");
        return new($"https://www.deepl.com/translator#{from}/{Texts.Language}/{Uri.EscapeDataString(escaped)}");
    }

    private static string Code(string tag) => tag.Split('-')[0].ToLowerInvariant();

    private static bool Same(string tag, string language) => Code(tag) == language;
}
