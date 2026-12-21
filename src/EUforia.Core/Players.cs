using System.Text.RegularExpressions;

namespace EUforia.Core;

public sealed record PlayerService(string Id, string Name);

/// <summary>Eingebetteter Player zu einem Link. Ohne feste Höhe gilt das Seitenverhältnis.</summary>
public sealed record Player(PlayerService Service, Uri Embed, double Ratio = 16.0 / 9, double? Height = null);

/// <summary>Erkennt Links zu Diensten, deren Inhalte direkt im Beitrag abgespielt werden können.</summary>
public static partial class Players
{
    /// <summary>Name der Seite, in die der Player eingebettet wird. Twitch verlangt ihn in der Adresse.</summary>
    public const string HostName = "euforia.example";

    private static readonly PlayerService
        YouTube = new("youtube", "YouTube"),
        Shorts = new("youtubeShorts", "YouTube Shorts"),
        Vimeo = new("vimeo", "Vimeo"),
        Twitch = new("twitch", "Twitch"),
        Giphy = new("giphy", "GIPHY"),
        Spotify = new("spotify", "Spotify"),
        AppleMusic = new("appleMusic", "Apple Music"),
        SoundCloud = new("soundcloud", "SoundCloud"),
        Flickr = new("flickr", "Flickr"),
        Bandcamp = new("bandcamp", "Bandcamp"),
        Plyr = new("plyr", "plyr.fm"),
        FreeMix = new("freemix", "FreeMix");

    public static IReadOnlyList<PlayerService> Services { get; } =
        [YouTube, Shorts, Vimeo, Twitch, Giphy, Spotify, AppleMusic, SoundCloud, Flickr, Bandcamp, Plyr, FreeMix];

    // Nur unverdächtige Zeichen gelangen in die Adresse des Players.
    [GeneratedRegex(@"^[\w-]+$", RegexOptions.ECMAScript)]
    private static partial Regex SafeId { get; }

    [GeneratedRegex(@"^(?:(\d{1,3})h)?(?:(\d{1,4})m)?(?:(\d{1,6})s?)?$", RegexOptions.ECMAScript)]
    private static partial Regex StartTime { get; }

    public static Player? Find(Uri link)
    {
        if (link.Scheme is not ("https" or "http")) return null;
        var host = link.Host.StartsWith("www.", StringComparison.Ordinal) ? link.Host[4..] : link.Host;
        var path = link.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var query = Query(link);
        string At(int i) => i < path.Length && SafeId.IsMatch(path[i]) ? path[i] : "";

        switch (host)
        {
            case "youtu.be":
                return OnYouTube(YouTube, At(0), query);
            case "youtube.com" or "m.youtube.com" or "music.youtube.com":
                return At(0) switch
                {
                    "shorts" => OnYouTube(Shorts, At(1), query),
                    "live" => OnYouTube(YouTube, At(1), query),
                    _ => OnYouTube(YouTube, query.GetValueOrDefault("v", ""), query),
                };
            case "vimeo.com" when At(0) is { Length: > 0 } id && id.All(char.IsAsciiDigit):
                // Nicht gelistete Videos haben einen zusätzlichen Schlüssel.
                var key = At(1) is { Length: > 0 } inPath ? inPath : query.GetValueOrDefault("h", "");
                return new(Vimeo, new($"https://player.vimeo.com/video/{id}?autoplay=1" + (SafeId.IsMatch(key) ? "&h=" + key : "")));
            case "twitch.tv" or "m.twitch.tv":
                if (At(0) == "videos") return At(1) is { Length: > 0 } video ? OnTwitch("video=" + video) : null;
                if (At(1) == "clip") return OnTwitchClip(At(2));
                return path.Length == 1 && At(0) is { Length: > 0 } channel ? OnTwitch("channel=" + channel) : null;
            case "clips.twitch.tv":
                return OnTwitchClip(At(0));
            case "giphy.com" when At(0) == "gifs":
                return OnGiphy(At(1).Split('-')[^1]);
            case "media.giphy.com" or "media0.giphy.com" or "media1.giphy.com" or "media2.giphy.com" or "media3.giphy.com" or "media4.giphy.com"
                when At(0) == "media" && path.Length > 2:
                return OnGiphy(At(path.Length - 2));
            case "i.giphy.com" when path.Length > 0:
                return OnGiphy(At(0) == "media" ? At(1) : path[0].Split('.')[0]);
            case "open.spotify.com":
                // Manchmal steht die Sprache davor: /intl-de/track/…
                var first = path.Length > 2 ? 1 : 0;
                return (At(first), At(first + 1)) is (("track" or "episode" or "show" or "album" or "playlist" or "artist") and var kind, { Length: > 0 } item)
                    ? new(Spotify, new($"https://open.spotify.com/embed/{kind}/{item}"), Height: kind is "album" or "playlist" or "artist" ? 380 : 232) : null;
            case "music.apple.com" when path.Length == 4 && At(1) is "playlist" or "album" or "song":
                var song = query.GetValueOrDefault("i", "");
                var single = path[1] == "song" || SafeId.IsMatch(song);
                return new(AppleMusic, new("https://embed.music.apple.com" + link.AbsolutePath + (SafeId.IsMatch(song) ? "?i=" + song : "")),
                    Height: single ? 175 : 450);
            case "soundcloud.com" when path.Length > 1:
                return new(SoundCloud, new("https://w.soundcloud.com/player/?auto_play=true&visual=false&hide_related=true&url="
                    + Uri.EscapeDataString("https://soundcloud.com" + link.AbsolutePath)), Height: path[1] == "sets" ? 380 : 166);
            case "flickr.com" when path is ["photos", _, "albums" or "sets", _] && At(3).Length > 0:
                return new(Flickr, new("https://embedr.flickr.com/photosets/" + path[3]));
            case "flickr.com" when path is ["groups", _, "pool"]:
                return new(Flickr, new("https://embedr.flickr.com/groups/" + path[1]));
            case "plyr.fm" when At(0) == "track" && At(1).Length > 0:
                return new(Plyr, new("https://plyr.fm/embed/track/" + path[1]), Height: 165);
            case "app.freemix.fm" when path.Length == 3 && path[0] == "track" && At(2).Length > 0:
                return new(FreeMix, new($"https://app.freemix.fm/embed/{path[1]}/{path[2]}"), Height: 175);
            default:
                return host.EndsWith(".bandcamp.com", StringComparison.Ordinal) && path is ["album" or "track", _]
                    ? new(Bandcamp, new("https://bandcamp.com/EmbeddedPlayer/url=" + Uri.EscapeDataString("https://" + host + link.AbsolutePath)
                        + "/size=large/bgcol=ffffff/linkcol=0687f5/minimal=true/transparent=true/"), 1)
                    : null;
        }
    }

    private static Player? OnYouTube(PlayerService service, string id, Dictionary<string, string> query)
    {
        if (!SafeId.IsMatch(id)) return null;
        var start = 0;
        if (StartTime.Match(query.GetValueOrDefault("t", "")) is { Success: true } t)
            start = Part(t.Groups[1]) * 3600 + Part(t.Groups[2]) * 60 + Part(t.Groups[3]);
        return new(service, new($"https://www.youtube-nocookie.com/embed/{id}?autoplay=1&playsinline=1&rel=0" + (start > 0 ? $"&start={start}" : "")),
            service == Shorts ? 9.0 / 16 : 16.0 / 9);

        static int Part(Group group) => group.Success ? int.Parse(group.ValueSpan, System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    private static Player OnTwitch(string content) => new(Twitch, new($"https://player.twitch.tv/?{content}&autoplay=true&parent={HostName}"));

    private static Player? OnTwitchClip(string id) =>
        id.Length == 0 ? null : new(Twitch, new($"https://clips.twitch.tv/embed?clip={id}&autoplay=true&parent={HostName}"));

    private static Player? OnGiphy(string id) => SafeId.IsMatch(id) ? new(Giphy, new("https://giphy.com/embed/" + id)) : null;

    /// <summary>
    /// GIFs aus der Auswahl von Bluesky und mu sind als Link zu Tenor oder Klipy gespeichert. Beide Apps laden sie nicht dort,
    /// sondern über einen Server von Bluesky. Das ist deshalb ein gewöhnliches Bild und kein Player.
    /// </summary>
    public static (Uri Image, double Ratio)? FindGif(Uri link)
    {
        var query = Query(link);
        if (!int.TryParse(query.GetValueOrDefault("ww"), out var width) || !int.TryParse(query.GetValueOrDefault("hh"), out var height)
            || width <= 0 || height <= 0) return null;
        var path = link.AbsolutePath;
        return link.Host switch
        {
            "media.tenor.com" when path.Contains("AAAAC", StringComparison.Ordinal) =>
                (new("https://t.gifs.bsky.app" + path.Replace("AAAAC", "AAAAM")), (double)width / height),
            "static.klipy.com" when path.StartsWith("/ii/", StringComparison.Ordinal) =>
                (new("https://k.gifs.bsky.app" + path), (double)width / height),
            _ => null,
        };
    }

    private static Dictionary<string, string> Query(Uri link)
    {
        var values = new Dictionary<string, string>();
        foreach (var pair in link.Query.TrimStart('?').Split('&'))
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2) values.TryAdd(parts[0], Uri.UnescapeDataString(parts[1]));
        }
        return values;
    }
}
