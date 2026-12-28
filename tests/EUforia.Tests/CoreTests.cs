using System.Buffers.Text;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Web;
using EUforia.Core;

namespace EUforia.Tests;

[TestClass]
public class FeedTests
{
    private static Post Parse(string record) => FeedParser.Parse(JsonDocument.Parse($$$"""
        {"feed":[{"post":{"uri":"at://did:plc:abc/app.bsky.feed.post/3k","author":{"did":"did:plc:abc","handle":"ola.eurosky.social"},
        "record":{{{record}}}}}]}
        """).RootElement).Posts.Single();

    [TestMethod]
    public void LinkPositionsAreUtf8Bytes()
    {
        var post = Parse("""
            {"text":"Zażółć 🇪🇺 euforia.eu!","facets":[{"index":{"byteStart":20,"byteEnd":30},
            "features":[{"$type":"app.bsky.richtext.facet#link","uri":"https://euforia.eu"}]}]}
            """);
        Assert.AreEqual("Zażółć 🇪🇺 |euforia.eu|!", string.Join('|', post.Text.Select(t => t.Text)));
        Assert.AreEqual("https://euforia.eu/", post.Text[1].Link!.ToString());
    }

    [TestMethod]
    [DoNotParallelize]
    public void PostsOpenInDeepL()
    {
        try
        {
            Texts.Use("pl");
            Assert.IsTrue(Translator.HasText(Parse("""{"text":"Hallo"}""")));
            Assert.IsFalse(Translator.HasText(Parse("""{"text":"🎄 2026!"}""")));
            Assert.AreEqual(@"https://www.deepl.com/translator#de/pl/Und%5C%2Foder%20100%25%20%23Test%0Aa%5C%5Cb%5C%7Cc",
                Translator.ToDeepL(Parse("""{"text":"Und/oder 100% #Test\na\\b|c","langs":["de"]}""")).AbsoluteUri);
            Assert.StartsWith("https://www.deepl.com/translator#en/pl/", Translator.ToDeepL(Parse("""{"text":"こんにちは","langs":["ja"]}""")).AbsoluteUri);
            var length = (string text) => Uri.UnescapeDataString(Translator.ToDeepL(Parse($$"""{"text":"{{text}}","langs":["de"]}""")).AbsoluteUri).Split("/pl/")[1];
            Assert.AreEqual(new string('x', 1499) + "…", length(new('x', 1501)));
            Assert.AreEqual(new string('x', 1498) + "…", length(new string('x', 1498) + "😊yy"));
        }
        finally { Texts.Use("pl"); }
    }

    [TestMethod]
    public void UnsafeLinksAreIgnored()
    {
        var post = Parse("""
            {"text":"klick","facets":[{"index":{"byteStart":0,"byteEnd":5},
            "features":[{"$type":"app.bsky.richtext.facet#link","uri":"file:///C:/x.exe"}]}]}
            """);
        Assert.IsNull(post.Text.Single().Link);
    }

    [TestMethod]
    public void SearchResultsAreParsed()
    {
        var page = FeedParser.Parse(JsonDocument.Parse("""
            {"posts":[{"uri":"at://did:plc:abc/app.bsky.feed.post/3k","author":{"did":"did:plc:abc","handle":"ola.eurosky.social"},"record":{"text":"Hej"}}]}
            """).RootElement);
        Assert.AreEqual("Hej", page.Posts.Single().Text.Single().Text);
    }

    [TestMethod]
    public void FeedsAreParsedWithoutSensitiveOnes()
    {
        var feeds = FeedParser.ParseFeeds(JsonDocument.Parse("""
            {"feeds":[{"uri":"at://a/app.bsky.feed.generator/x","displayName":"Nauka","creator":{"handle":"ola.test"},"description":"Opis\n"},
            {"uri":"at://b/app.bsky.feed.generator/y","displayName":"Y","creator":{"handle":"b.test","labels":[{"val":"porn"}]}},{}]}
            """).RootElement);
        Assert.AreEqual(new FeedInfo(new("at://a/app.bsky.feed.generator/x", "Nauka", null), "ola.test", "Opis"), feeds.Single());
    }

    [TestMethod]
    public void WindowBoundsSurviveSaving()
    {
        var old = JsonSerializer.Deserialize<AppSettings>("""{"Languages":["pl"]}""")!;
        Assert.IsNull(old.Window);
        var saved = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(old with { Window = new(-1900, 40, 1240, 900, true) }))!;
        Assert.AreEqual(new WindowBounds(-1900, 40, 1240, 900, true), saved.Window);
    }

    [TestMethod]
    public void OldSettingsGetForYouAndPinsSurviveSaving()
    {
        var old = JsonSerializer.Deserialize<AppSettings>("""{"Languages":["pl"],"ShowPostsWithoutLanguage":true}""")!;
        Assert.AreEqual(PinnedFeed.ForYou, old.Feeds.Single());
        var none = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(old with { Feeds = [] }))!;
        Assert.IsEmpty(none.Feeds);
        Assert.AreEqual("pl", none.Languages.Single());
    }

    [TestMethod]
    [DataRow("Przedsiębiorca, student. 🇵🇱🇪🇺🇺🇦", "Przedsiębiorca, student. |[🇵🇱🇪🇺🇺🇦]")]
    [DataRow("🏴󠁧󠁢󠁳󠁣󠁴󠁿 a 🏴 b 😀 🇵", "[🏴󠁧󠁢󠁳󠁣󠁴󠁿]| a 🏴 b 😀 🇵")]
    [DataRow("", "")]
    public void FlagsAreFound(string text, string expected) =>
        Assert.AreEqual(expected, string.Join('|', Flags.Split(text).Select(p => p.IsFlag ? $"[{p.Text}]" : p.Text)));

    [TestMethod]
    public void ProfileIsParsed()
    {
        var profile = FeedParser.ParseProfile(JsonDocument.Parse("""
            {"did":"did:plc:abc","handle":"ola.eurosky.social","displayName":" ","banner":"https://cdn.test/b","description":" Hej ","pronouns":"ona/jej","followersCount":36294927,"postsCount":3}
            """).RootElement);
        Assert.AreEqual(new Profile("ola.eurosky.social", "ola.eurosky.social", null)
            { Banner = new("https://cdn.test/b"), Description = "Hej", Pronouns = "ona/jej", Links = profile.Links, Followers = 36294927, Posts = 3, Did = "did:plc:abc" }, profile);
        Assert.IsEmpty(profile.Links);
    }

    [TestMethod]
    [DataRow("""{"links":[{"url":"https://a.test/x","title":"Blog"},{"url":"https://b.test/"},{"url":"file:///C:/x.exe"}],"website":"https://old.test"}""", "Blog,b.test")]
    [DataRow("""{"links":[],"website":"https://old.test/"}""", "old.test")]
    public void ProfileLinks(string profile, string expected) =>
        Assert.AreEqual(expected, string.Join(',', FeedParser.ParseProfile(JsonDocument.Parse(profile).RootElement).Links.Select(l => l.Title)));

    [TestMethod]
    public void MentionsAndRepostersLeadToProfiles()
    {
        var post = FeedParser.Parse(JsonDocument.Parse("""
            {"feed":[{"post":{"uri":"at://did:plc:abc/app.bsky.feed.post/3k","author":{"did":"did:plc:abc","handle":"ola.eurosky.social"},
            "record":{"text":"@jan","facets":[{"index":{"byteStart":0,"byteEnd":4},"features":[{"$type":"app.bsky.richtext.facet#mention","did":"did:plc:jan"}]}]}},
            "reason":{"by":{"did":"did:plc:ewa","handle":"ewa.test","displayName":"Ewa"}}}]}
            """).RootElement).Posts.Single();
        Assert.AreEqual("did:plc:abc", post.AuthorDid);
        Assert.AreEqual("did:plc:jan", post.Text.Single().MentionedDid);
        Assert.AreEqual(new Person("did:plc:ewa", "Ewa"), post.RepostedBy);
    }

    [TestMethod]
    public async Task WithoutSettingsNothingIsFiltered()
    {
        var timeline = new FilteredTimeline((_, _) => Task.FromResult(new TimelinePage([Parse("""{"text":"x","langs":["en"]}""")], null)), null);
        Assert.HasCount(1, await timeline.NextAsync());
        Assert.AreEqual(0, timeline.Hidden);
    }

    [TestMethod]
    public void BrokenPostDoesNotBreakTimeline()
    {
        var page = FeedParser.Parse(JsonDocument.Parse("""{"feed":[{"post":{}},{"post":5}],"cursor":"c"}""").RootElement);
        Assert.IsEmpty(page.Posts);
        Assert.AreEqual("c", page.Cursor);
    }

    [TestMethod]
    [DataRow("""["de"]""", true)]
    [DataRow("""["de-AT"]""", true)]
    [DataRow("""["en","pl"]""", true)]
    [DataRow("""["fr"]""", false)]
    [DataRow("""["den"]""", false)]
    [DataRow("[]", false)]
    public void LanguageFilter(string langs, bool expected) =>
        Assert.AreEqual(expected, new AppSettings().Accepts(Parse($$"""{"text":"x","langs":{{langs}}}""")));

    [TestMethod]
    public void PostsWithoutLanguageCanBeShown() =>
        Assert.IsTrue(new AppSettings { ShowPostsWithoutLanguage = true }.Accepts(Parse("""{"text":"x"}""")));

    [TestMethod]
    public async Task TimelineLoadsMoreUntilEnoughMatches()
    {
        var german = Parse("""{"text":"x","langs":["de"]}""");
        var calls = 0;
        var timeline = new FilteredTimeline((_, _) =>
        {
            calls++;
            var posts = Enumerable.Range(0, 20).Select(i => german with { AtUri = $"{calls}/{i}", Languages = [i < 8 ? "de" : "fr"] });
            return Task.FromResult(new TimelinePage([.. posts], $"c{calls}"));
        }, new AppSettings());

        Assert.HasCount(24, await timeline.NextAsync());
        Assert.AreEqual(3, calls);
        Assert.AreEqual(36, timeline.Hidden);
        Assert.IsFalse(timeline.AtEnd);
    }

    [TestMethod]
    public async Task NewPostsAreFoundWithoutLoading()
    {
        var old = Parse("""{"text":"alt","langs":["pl"]}""");
        var foreign = Parse("""{"text":"x","langs":["fr"]}""") with { AtUri = "at://x/fr" };
        var timeline = new FilteredTimeline((_, _) => Task.FromResult(new TimelinePage([old], null)), new AppSettings { HiddenPosts = ["at://x/hidden"] });
        await timeline.NextAsync();
        Assert.IsEmpty(timeline.NewIn(new([old, foreign, old with { AtUri = "at://x/hidden" }], null)));
        Assert.AreEqual("at://x/new", timeline.NewIn(new([old with { AtUri = "at://x/new" }, old], null)).Single().AtUri);
    }

    [TestMethod]
    public async Task FoundPostsSurviveLaterError()
    {
        var post = Parse("""{"text":"x","langs":["pl"]}""");
        var timeline = new FilteredTimeline((cursor, _) => cursor is null
            ? Task.FromResult(new TimelinePage([post], "c1")) : throw new HttpRequestException(), new AppSettings());
        Assert.HasCount(1, await timeline.NextAsync());
        Assert.IsFalse(timeline.AtEnd);
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => timeline.NextAsync());
    }
}

[TestClass]
public class QuoteTests
{
    [TestMethod]
    [DoNotParallelize]
    public void EveryDayHasQuote()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        Assert.AreNotEqual(Quotes.ForDay(today), Quotes.ForDay(today.AddDays(1)));
        foreach (var version in new Func<DailyQuote, Quote>[] { q => q.Pl, q => q.De, q => q.En })
        {
            var quotes = Quotes.All.Select(version).ToList();
            Assert.HasCount(Quotes.All.Count, quotes.Select(q => q.Text).Distinct());
            Assert.IsTrue(quotes.All(q => q.Text.Length <= 140 && q.Author.Length > 0 && q.Work.Length > 0),
                string.Join(" | ", quotes.Where(q => q.Text.Length > 140).Select(q => q.Text)));
        }
        Texts.Use("de");
        Assert.AreEqual(Quotes.All[today.DayNumber % Quotes.All.Count].De, Quotes.ForDay(today));
        Texts.Use("pl");
    }
}

[TestClass]
public class PlayerTests
{
    [TestMethod]
    [DataRow("https://www.youtube.com/watch?v=dQw4w9WgXcQ&t=1m5s", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?autoplay=1&playsinline=1&rel=0&start=65")]
    [DataRow("https://youtu.be/dQw4w9WgXcQ?si=abc", "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?autoplay=1&playsinline=1&rel=0")]
    [DataRow("https://youtube.com/shorts/abc_-1", "https://www.youtube-nocookie.com/embed/abc_-1?autoplay=1&playsinline=1&rel=0")]
    [DataRow("https://vimeo.com/76979871/ab12", "https://player.vimeo.com/video/76979871?autoplay=1&h=ab12")]
    [DataRow("https://www.twitch.tv/videos/123", "https://player.twitch.tv/?video=123&autoplay=true&parent=euforia.example")]
    [DataRow("https://giphy.com/gifs/lustige-katze-Xy12", "https://giphy.com/embed/Xy12")]
    [DataRow("https://media2.giphy.com/media/v1.abc/Xy12/giphy.gif", "https://giphy.com/embed/Xy12")]
    [DataRow("https://open.spotify.com/intl-de/track/4uLU6?si=1", "https://open.spotify.com/embed/track/4uLU6")]
    [DataRow("https://music.apple.com/pl/album/x/123?i=456", "https://embed.music.apple.com/pl/album/x/123?i=456")]
    [DataRow("https://soundcloud.com/a/b?in=x", "https://w.soundcloud.com/player/?auto_play=true&visual=false&hide_related=true&url=https%3A%2F%2Fsoundcloud.com%2Fa%2Fb")]
    [DataRow("https://www.flickr.com/photos/a/albums/721/", "https://embedr.flickr.com/photosets/721")]
    [DataRow("https://band.bandcamp.com/album/x", "https://bandcamp.com/EmbeddedPlayer/url=https%3A%2F%2Fband.bandcamp.com%2Falbum%2Fx/size=large/bgcol=ffffff/linkcol=0687f5/minimal=true/transparent=true/")]
    [DataRow("https://plyr.fm/track/12", "https://plyr.fm/embed/track/12")]
    [DataRow("https://app.freemix.fm/track/did:plc:a/3abc", "https://app.freemix.fm/embed/did:plc:a/3abc")]
    [DataRow("https://www.youtube.com/@kanal", null)]
    [DataRow("https://www.youtube.com/watch?v=a%22b", null)]
    [DataRow("https://youtube.com.evil.test/watch?v=a", null)]
    [DataRow("https://open.spotify.com/user/x", null)]
    [DataRow("https://music.apple.com/pl/browse", null)]
    [DataRow("https://euforia.eu/album/x", null)]
    public void FindsPlayer(string link, string? embed) => Assert.AreEqual(embed, Players.Find(new(link))?.Embed.OriginalString);

    [TestMethod]
    public void GifIsShownAsImage()
    {
        var post = FeedParser.ParsePost(JsonDocument.Parse("""
            {"uri":"at://did:plc:abc/app.bsky.feed.post/3k","cid":"c","author":{"did":"did:plc:abc","handle":"ola.test"},"record":{"text":""},
            "embed":{"$type":"app.bsky.embed.external#view","external":{"uri":"https://media.tenor.com/abAAAAC/kot.gif?hh=200&ww=400","title":"Kot","description":""} } }
            """).RootElement);
        Assert.IsNull(post.Card);
        Assert.AreEqual(("https://t.gifs.bsky.app/abAAAAM/kot.gif", 2.0), (post.Images[0].Thumb.ToString(), post.Images[0].Ratio));
    }

    [TestMethod]
    public void PlayersCanBeSwitchedOff()
    {
        var youTube = Players.Services[0];
        var settings = new AppSettings().AllowPlayer(youTube, false);
        Assert.IsTrue(!settings.CanPlay(youTube) && settings.CanPlay(Players.Services[1]));
        Assert.IsTrue(settings.AllowPlayer(youTube, true).CanPlay(youTube));
    }
}

[TestClass]
public class ActionTests
{
    private static readonly Post Post = FeedParser.ParsePost(JsonDocument.Parse("""
        {"uri":"at://did:plc:abc/app.bsky.feed.post/3k","cid":"c1","author":{"did":"did:plc:abc","handle":"ola.test"},"likeCount":4,
        "viewer":{"repost":"at://did:plc:me/app.bsky.feed.repost/r"},"repostCount":2,
        "record":{"text":"Hej","reply":{"root":{"uri":"at://root","cid":"c0"},"parent":{"uri":"at://p","cid":"cp"}}}}
        """).RootElement);

    [TestMethod]
    public async Task LikeAndUnlike()
    {
        var writer = new FakeWriter();
        var actions = new PostActions(writer);
        var state = actions.StateOf(Post);
        await actions.ToggleLikeAsync(Post);
        Assert.AreEqual((5L, "at://did:plc:me/app.bsky.feed.like/1"), (state.Likes, state.LikeUri));
        Assert.AreEqual("""{"subject":{"uri":"at://did:plc:abc/app.bsky.feed.post/3k","cid":"c1"}}""", writer.Record);
        actions.Refresh(Post); // Server kennt das Like noch nicht
        Assert.AreEqual(5, state.Likes);
        await actions.ToggleLikeAsync(Post);
        Assert.AreEqual((4L, (string?)null), (state.Likes, state.LikeUri));
        await actions.ToggleRepostAsync(Post);
        Assert.AreEqual("at://did:plc:me/app.bsky.feed.repost/r", writer.Deleted);
        Assert.AreEqual(1, state.Reposts);
    }

    [TestMethod]
    public async Task FailedLikeIsReverted()
    {
        var actions = new PostActions(new FakeWriter { Fail = true });
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => actions.ToggleLikeAsync(Post));
        Assert.AreEqual((4L, (string?)null), (actions.StateOf(Post).Likes, actions.StateOf(Post).LikeUri));
    }

    [TestMethod]
    public async Task ReplyRefersToRootAndParent()
    {
        var writer = new FakeWriter();
        var reply = await new PostActions(writer).ReplyAsync(Post, " Zażółć #Łódź, https://euforia.eu/a. ", "pl", new("Ja", "ja.test", null), "did:plc:me");
        var record = JsonDocument.Parse(writer.Record!).RootElement;
        Assert.AreEqual("at://root", record.GetProperty("reply").GetProperty("root").GetProperty("uri").GetString());
        Assert.AreEqual(Post.AtUri, record.GetProperty("reply").GetProperty("parent").GetProperty("uri").GetString());
        Assert.AreEqual("Zażółć |#Łódź|, |https://euforia.eu/a|.", string.Join('|', reply.Text.Select(t => t.Text)));
        Assert.AreEqual("did:plc:me", reply.AuthorDid);
        Assert.AreEqual("pl", reply.Languages.Single());
    }

    [TestMethod]
    public async Task NewPostHasNoReply()
    {
        var writer = new FakeWriter();
        var post = await new PostActions(writer).PublishAsync("Dzień dobry!\n", "de", null, new("Ja", "ja.test", null), "did:plc:me");
        Assert.AreEqual("""{"text":"Dzie\u0144 dobry!","langs":["de"]}""", writer.Record);
        Assert.AreEqual(("Dzień dobry!", (PostRef?)null), (post.Text.Single().Text, post.Root));
    }

    [TestMethod]
    public async Task QuotesAreEmbeddedAloneOrWithMedia()
    {
        var writer = new FakeWriter();
        var actions = new PostActions(writer);
        var me = new Profile("Ja", "ja.test", null);
        await actions.PublishAsync("Hej", "pl", null, me, "did:plc:me", quote: Post);
        var embed = JsonDocument.Parse(writer.Record!).RootElement.GetProperty("embed");
        Assert.AreEqual("app.bsky.embed.record", embed.GetProperty("$type").GetString());
        Assert.AreEqual((Post.AtUri, Post.Cid), (embed.GetProperty("record").GetProperty("uri").GetString(), embed.GetProperty("record").GetProperty("cid").GetString()));

        await actions.PublishAsync("", "pl", null, me, "did:plc:me", [new ImageUpload(new byte[1], "image/jpeg", 4, 3, "")], quote: Post);
        embed = JsonDocument.Parse(writer.Created[1].Record).RootElement.GetProperty("embed");
        Assert.AreEqual("app.bsky.embed.recordWithMedia", embed.GetProperty("$type").GetString());
        Assert.AreEqual("app.bsky.embed.images", embed.GetProperty("media").GetProperty("$type").GetString());
        Assert.AreEqual(Post.AtUri, embed.GetProperty("record").GetProperty("record").GetProperty("uri").GetString());

        // Bei einem langen Beitrag zitiert nur der erste Teil.
        var parts = new FakeWriter();
        await new PostActions(parts).PublishLongAsync([("", "Eins"), (" ", "Zwei")], "pl", null, me, "did:plc:me", quote: Post);
        Assert.Contains("app.bsky.embed.record", parts.Created[0].Record);
        Assert.DoesNotContain("app.bsky.embed.record", parts.Created[1].Record);
    }

    [TestMethod]
    public void QuotesShowTheirMedia()
    {
        static QuotedPost Quote(string embeds, string labels = "") => FeedParser.Parse(JsonDocument.Parse($$"""
            {"posts":[{"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},"record":{"text":"Seht"},
             "embed":{"$type":"app.bsky.embed.record#view","record":{"$type":"app.bsky.embed.record#viewRecord","uri":"at://did:plc:b/app.bsky.feed.post/2","cid":"d",
              "author":{"did":"did:plc:b","handle":"b.test","avatar":"https://x.test/b.jpg"},"value":{"text":""},"labels":[{{labels}}],"embeds":[{{embeds}}] } } } ]}
            """).RootElement).Posts[0].Quote!;

        var pictures = Quote("""{"$type":"app.bsky.embed.images#view","images":[{"alt":"Bild","thumb":"https://x.test/t.jpg","fullsize":"https://x.test/f.jpg","aspectRatio":{"width":600,"height":500}}]}""",
            """{"val":"nudity"}""");
        Assert.AreEqual(1.2, pictures.Images.Single().Ratio);
        Assert.AreEqual("https://x.test/b.jpg", pictures.Avatar!.AbsoluteUri);
        CollectionAssert.AreEqual(new[] { "nudity" }, pictures.Labels.ToArray());

        Assert.IsTrue(Quote("""{"$type":"app.bsky.embed.video#view","playlist":"https://x.test/v.m3u8","thumbnail":"https://x.test/v.jpg"}""").HasVideo);
        Assert.AreEqual("Titel", Quote("""{"$type":"app.bsky.embed.external#view","external":{"uri":"https://y.test/","title":"Titel","description":""}}""").Card!.Title);
        // Ein Zitat im Zitat mit Bildern: nur die Bilder zählen.
        Assert.HasCount(1, Quote("""{"$type":"app.bsky.embed.recordWithMedia#view","media":{"$type":"app.bsky.embed.images#view","images":[{"thumb":"https://x.test/t.jpg"}]},"record":{"record":{"$type":"app.bsky.embed.record#viewNotFound"}}}""").Images);
        Assert.IsEmpty(Quote("").Images);
    }

    [TestMethod]
    public async Task ContentWarningsAreSelfLabels()
    {
        var writer = new FakeWriter();
        await new PostActions(writer).PublishLongAsync([("", "Eins"), (" ", "Zwei")], "pl", null, new("Ja", "ja.test", null), "did:plc:me", labels: ["nudity", "graphic-media"]);
        var labels = JsonDocument.Parse(writer.Created[0].Record).RootElement.GetProperty("labels");
        Assert.AreEqual("""{"$type":"com.atproto.label.defs#selfLabels","values":[{"val":"nudity"},{"val":"graphic-media"}]}""", labels.GetRawText());
        Assert.DoesNotContain("labels", writer.Created[1].Record);
    }

    [TestMethod]
    public async Task ImagesAreUploadedAndEmbedded()
    {
        var writer = new FakeWriter();
        var images = Enumerable.Range(1, 4).Select(i => new ImageUpload(new byte[i], "image/jpeg", 4, 3, $" Bild {i} ")).ToList();
        await new PostActions(writer).PublishAsync("", "pl", null, new("Ja", "ja.test", null), "did:plc:me", images);
        Assert.HasCount(4, writer.Uploads);
        Assert.AreEqual("""{"text":"","langs":["pl"],"embed":{"$type":"app.bsky.embed.images","images":[{"image":{"$type":"blob","size":1},"alt":"Bild 1","aspectRatio":{"width":4,"height":3}},""",
            writer.Record![..165]);
    }

    [TestMethod]
    public async Task MoreThanFourImagesBecomeAGallery()
    {
        var writer = new FakeWriter();
        var images = Enumerable.Range(1, 12).Select(i => new ImageUpload(new byte[i], "image/jpeg", 4, 3, $" Bild {i} ")).ToList();
        await new PostActions(writer).PublishAsync("", "pl", null, new("Ja", "ja.test", null), "did:plc:me", images);
        Assert.HasCount(10, writer.Uploads);
        var embed = JsonDocument.Parse(writer.Record!).RootElement.GetProperty("embed");
        Assert.AreEqual("app.bsky.embed.gallery", embed.GetProperty("$type").GetString());
        Assert.AreEqual(10, embed.GetProperty("items").GetArrayLength());
        Assert.AreEqual("""{"image":{"$type":"blob","size":5},"alt":"Bild 5","aspectRatio":{"width":4,"height":3},"$type":"app.bsky.embed.gallery#image"}""", embed.GetProperty("items")[4].GetRawText());
    }

    [TestMethod]
    public void HashtagKeepsItsTag()
    {
        var post = FeedParser.ParsePost(JsonDocument.Parse("""
            {"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},
             "record":{"text":"Hej #EUforia","facets":[{"index":{"byteStart":4,"byteEnd":12},"features":[{"$type":"app.bsky.richtext.facet#tag","tag":"EUforia"}]}]}}
            """).RootElement);
        Assert.AreEqual(("#EUforia", "EUforia"), (post.Text[1].Text, post.Text[1].Tag));
    }

    [TestMethod]
    public async Task GatesUseThePostKey()
    {
        var writer = new FakeWriter();
        var rules = new InteractionSettings { Anyone = false, Followers = true, Lists = [new("at://did:plc:me/app.bsky.graph.list/l1", "Rodzina")], AllowQuotes = false };
        await new PostActions(writer).PublishAsync("Hej", "pl", null, new("Ja", "ja.test", null), "did:plc:me", interactions: rules);
        CollectionAssert.AreEqual(new[] { "app.bsky.feed.post", "app.bsky.feed.threadgate", "app.bsky.feed.postgate" }, writer.Created.Select(c => c.Collection).ToArray());
        Assert.AreEqual(("1", "1"), (writer.Created[1].Rkey, writer.Created[2].Rkey));
        Assert.AreEqual("""{"post":"at://did:plc:me/app.bsky.feed.post/1","allow":[{"$type":"app.bsky.feed.threadgate#followerRule"},{"$type":"app.bsky.feed.threadgate#listRule","list":"at://did:plc:me/app.bsky.graph.list/l1"}]}""", writer.Created[1].Record);
        Assert.AreEqual("""{"post":"at://did:plc:me/app.bsky.feed.post/1","embeddingRules":[{"$type":"app.bsky.feed.postgate#disableRule"}]}""", writer.Created[2].Record);
    }

    [TestMethod]
    public async Task NobodyAndAnyone()
    {
        var writer = new FakeWriter();
        await new PostActions(writer).PublishAsync("Hej", "pl", null, new("Ja", "ja.test", null), "did:plc:me", interactions: new() { Anyone = false });
        Assert.AreEqual("""{"post":"at://did:plc:me/app.bsky.feed.post/1","allow":[]}""", writer.Created[1].Record);
        var open = new FakeWriter();
        await new PostActions(open).PublishAsync("Hej", "pl", null, new("Ja", "ja.test", null), "did:plc:me", interactions: new());
        Assert.AreEqual(1, open.Created.Count);
    }

    [TestMethod]
    public async Task FailedGateRemovesThePost()
    {
        var writer = new FakeWriter { FailOn = "app.bsky.feed.threadgate" };
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() =>
            new PostActions(writer).PublishAsync("Hej", "pl", null, new("Ja", "ja.test", null), "did:plc:me", interactions: new() { Anyone = false }));
        Assert.AreEqual("at://did:plc:me/app.bsky.feed.post/1", writer.Deleted);
    }

    [TestMethod]
    public void InteractionsSurviveSaving()
    {
        var settings = new AppSettings { Interactions = new() { Anyone = false, Mentioned = true, Lists = [new("at://l", "Lista")], AllowQuotes = false } };
        var back = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(settings))!.Interactions;
        Assert.AreEqual((false, true, "Lista", false, false), (back.Anyone, back.Mentioned, back.Lists.Single().Name, back.AllowQuotes, back.Nobody));
    }

    [TestMethod]
    public void BioFindsHandlesButNotOtherNetworks()
    {
        var segments = Facets.Split("Piszę z @jan.eurosky.social, na IG @jan, mail jan@example.com i #EUforia.");
        var links = segments.Where(s => s.Link is not null).Select(s => (s.Text, s.MentionedDid, s.Tag)).ToArray();
        CollectionAssert.AreEqual(new[] { ("@jan.eurosky.social", (string?)"jan.eurosky.social", (string?)null), ("#EUforia", null, "EUforia") }, links);
        Assert.AreEqual("Piszę z @jan.eurosky.social, na IG @jan, mail jan@example.com i #EUforia.", string.Concat(segments.Select(s => s.Text)));
    }

    [TestMethod]
    public async Task MentionsGetTheDid()
    {
        var writer = new FakeWriter();
        var actions = new PostActions(writer, handle => Task.FromResult(handle == "anna.bsky.social" ? "did:plc:anna" : null));
        await actions.PublishAsync("Cześć @anna.bsky.social i @nikt.example!", "pl", null, new("Ja", "ja.test", null), "did:plc:me");
        StringAssert.Contains(writer.Record, """{"index":{"byteStart":8,"byteEnd":25},"features":[{"$type":"app.bsky.richtext.facet#mention","did":"did:plc:anna"}]}""");
        Assert.AreEqual(1, JsonDocument.Parse(writer.Record!).RootElement.GetProperty("facets").GetArrayLength());
    }

    [TestMethod]
    public void TimelineShowsCommentsUnderTheirPost()
    {
        var t = DateTimeOffset.Now;
        Post P(string uri, int minute, PostRef? root = null, Person? by = null, Post? top = null, Post? parent = null) => new()
        {
            AtUri = uri, Cid = "c", Root = root, RepostedBy = by, ThreadRoot = top, ThreadParent = parent, AuthorDid = "d", AuthorName = "n",
            AuthorHandle = "h", CreatedAt = t.AddMinutes(minute), Text = [], Languages = [], WebUri = new("https://bsky.app"),
        };
        var r = new PostRef("at://r", "c");
        var top = P("at://r", 0);
        var page = new TimelinePage([
            P("1", 0),
            P("c3", 3, r, top: top, parent: P("c2", 2, r)),
            P("c1", 1, r, top: top, parent: top),
            P("x", 5, r, new("did:plc:x", "X")),
            P("orphan", 4, r),
            P("at://r", 0),
        ], "next").WithLatestComments();
        Assert.AreEqual("1,at://r,x|next", string.Join(",", page.Posts.Select(p => p.AtUri)) + "|" + page.Cursor);
        Assert.AreEqual("c2,c3", string.Join(",", page.Posts[1].Comments.Select(p => p.AtUri)));
    }

    [TestMethod]
    public void MutedWordsHideWholeWordsPhrasesAndTags()
    {
        var now = DateTimeOffset.UtcNow;
        Post P(params TextSegment[] text) => new()
        {
            AtUri = "u", Cid = "c", AuthorDid = "d", AuthorName = "n", AuthorHandle = "h", CreatedAt = now, Text = text, Languages = [], WebUri = new("https://bsky.app"),
        };
        var post = P(new("Heute wieder Gaspreise und kalte "), new("#Wohnung", Tag: "Wohnung"), new(" in Kraków."));
        List<MutedWord> M(MutedWord w) => [w];
        Assert.IsTrue(MutedWords.Hides(post, M(new MutedWord("gaspreise")), now));
        Assert.IsFalse(MutedWords.Hides(post, M(new MutedWord("gas")), now), "only whole words");
        Assert.IsTrue(MutedWords.Hides(post, M(new MutedWord("wieder gas")), now), "phrases anywhere");
        Assert.IsTrue(MutedWords.Hides(post, M(new MutedWord("wohnung", TagsOnly: true)), now));
        Assert.IsFalse(MutedWords.Hides(post, M(new MutedWord("kraków", TagsOnly: true)), now), "tags only");
        Assert.IsTrue(MutedWords.Hides(post, M(new MutedWord("KRAKÓW")), now));
        Assert.IsFalse(MutedWords.Hides(post, M(new MutedWord("gaspreise", Expires: now.AddMinutes(-1))), now), "expired");
    }

    [TestMethod]
    public void MutedWordsKeepOtherPreferences()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"preferences":[{"$type":"app.bsky.actor.defs#adultContentPref","enabled":false},
            {"$type":"app.bsky.actor.defs#mutedWordsPref","items":[{"id":"a","value":"gas","targets":["tag"],"actorTarget":"all"}]}]}
            """);
        var words = MutedWords.Parse(json.RootElement);
        Assert.AreEqual("gas|True", $"{words[0].Value}|{words[0].TagsOnly}");
        var put = MutedWords.WithWords(json.RootElement, [.. words, new("prąd")]).ToJsonString();
        StringAssert.Contains(put, "adultContentPref");
        StringAssert.Contains(put, "\"id\":\"a\"");
        StringAssert.Contains(put, "\"targets\":[\"content\",\"tag\"]");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Count(put, "mutedWordsPref"));
    }

    // Rechte früherer Versionen, die von Scope abweichen: erster Stand von 1.0.1 und das 1.0.1 aus dem Store (aus dem Paket gelesen).
    private static readonly string[] ReleasedScopes =
    [
        "atproto repo?collection=app.bsky.feed.like&collection=app.bsky.feed.repost&collection=app.bsky.feed.post&collection=app.bsky.feed.threadgate&collection=app.bsky.feed.postgate&collection=app.bsky.graph.follow&collection=app.bsky.graph.block&collection=app.bsky.graph.listitem&collection=app.bsky.graph.listblock&action=create&action=delete repo:app.bsky.actor.profile?action=create&action=update blob?accept=image/*&accept=video/* rpc?lxm=com.atproto.repo.uploadBlob&lxm=app.bsky.video.getUploadLimits&lxm=app.bsky.feed.getTimeline&lxm=app.bsky.feed.getPostThread&lxm=app.bsky.graph.muteActor&lxm=app.bsky.graph.unmuteActor&lxm=app.bsky.feed.getFeed&lxm=app.bsky.feed.getFeedSkeleton&lxm=app.bsky.unspecced.getPopularFeedGenerators&lxm=app.bsky.feed.searchPosts&lxm=app.bsky.feed.getAuthorFeed&lxm=app.bsky.actor.getProfile&lxm=app.bsky.graph.getLists&lxm=app.bsky.feed.getPosts&lxm=app.bsky.notification.listNotifications&lxm=app.bsky.notification.getUnreadCount&lxm=app.bsky.notification.updateSeen&lxm=app.bsky.notification.putActivitySubscription&lxm=app.bsky.actor.getPreferences&lxm=app.bsky.actor.putPreferences&lxm=app.bsky.graph.getMutes&lxm=app.bsky.graph.getBlocks&lxm=app.bsky.graph.getListMutes&lxm=app.bsky.graph.getListBlocks&lxm=app.bsky.graph.muteActorList&lxm=app.bsky.graph.unmuteActorList&lxm=app.bsky.graph.getList&lxm=app.bsky.graph.getListsWithMembership&lxm=com.atproto.moderation.createReport&lxm=app.bsky.labeler.getServices&aud=*",
        "atproto repo?collection=app.bsky.feed.like&collection=app.bsky.feed.repost&collection=app.bsky.feed.post&collection=app.bsky.feed.threadgate&collection=app.bsky.feed.postgate&collection=app.bsky.graph.follow&collection=app.bsky.graph.block&collection=app.bsky.graph.listitem&collection=app.bsky.graph.listblock&action=create&action=delete repo:app.bsky.actor.profile?action=create&action=update repo:app.bsky.actor.link repo:app.bsky.feed.post?action=update blob?accept=image/*&accept=video/* rpc?lxm=com.atproto.repo.uploadBlob&lxm=app.bsky.video.getUploadLimits&lxm=app.bsky.feed.getTimeline&lxm=app.bsky.feed.getPostThread&lxm=app.bsky.graph.muteActor&lxm=app.bsky.graph.unmuteActor&lxm=app.bsky.feed.getFeed&lxm=app.bsky.feed.getFeedSkeleton&lxm=app.bsky.unspecced.getPopularFeedGenerators&lxm=app.bsky.feed.searchPosts&lxm=app.bsky.feed.getAuthorFeed&lxm=app.bsky.actor.getProfile&lxm=app.bsky.graph.getLists&lxm=app.bsky.feed.getPosts&lxm=app.bsky.notification.listNotifications&lxm=app.bsky.notification.getUnreadCount&lxm=app.bsky.notification.updateSeen&lxm=app.bsky.notification.putActivitySubscription&lxm=app.bsky.actor.getPreferences&lxm=app.bsky.actor.putPreferences&lxm=app.bsky.graph.getMutes&lxm=app.bsky.graph.getBlocks&lxm=app.bsky.graph.getListMutes&lxm=app.bsky.graph.getListBlocks&lxm=app.bsky.graph.muteActorList&lxm=app.bsky.graph.unmuteActorList&lxm=app.bsky.graph.getList&lxm=app.bsky.graph.getListsWithMembership&lxm=com.atproto.moderation.createReport&lxm=app.bsky.labeler.getServices&lxm=app.bsky.bookmark.createBookmark&lxm=app.bsky.bookmark.deleteBookmark&lxm=app.bsky.bookmark.getBookmarks&lxm=chat.bsky.convo.listConvos&lxm=chat.bsky.convo.getConvo&lxm=chat.bsky.convo.getConvoForMembers&lxm=chat.bsky.convo.getConvoAvailability&lxm=chat.bsky.convo.getMessages&lxm=chat.bsky.convo.sendMessage&lxm=chat.bsky.convo.updateRead&lxm=chat.bsky.convo.updateAllRead&lxm=chat.bsky.convo.acceptConvo&lxm=chat.bsky.convo.leaveConvo&lxm=chat.bsky.convo.muteConvo&lxm=chat.bsky.convo.unmuteConvo&lxm=chat.bsky.convo.deleteMessageForSelf&lxm=chat.bsky.convo.getLog&aud=*",
        // 1.2.0 bis 1.4.0
        "atproto repo?collection=app.bsky.feed.like&collection=app.bsky.feed.repost&collection=app.bsky.feed.post&collection=app.bsky.feed.threadgate&collection=app.bsky.feed.postgate&collection=app.bsky.graph.follow&collection=app.bsky.graph.block&collection=app.bsky.graph.listitem&collection=app.bsky.graph.listblock&action=create&action=delete repo:app.bsky.actor.profile?action=create&action=update repo:app.bsky.actor.link repo:app.bsky.feed.post?action=update blob?accept=image/*&accept=video/* rpc?lxm=com.atproto.repo.uploadBlob&lxm=app.bsky.video.getUploadLimits&lxm=app.bsky.feed.getTimeline&lxm=app.bsky.feed.getPostThread&lxm=app.bsky.graph.muteActor&lxm=app.bsky.graph.unmuteActor&lxm=app.bsky.feed.getFeed&lxm=app.bsky.feed.getFeedSkeleton&lxm=app.bsky.unspecced.getPopularFeedGenerators&lxm=app.bsky.feed.searchPosts&lxm=app.bsky.feed.getAuthorFeed&lxm=app.bsky.actor.getProfile&lxm=app.bsky.graph.getFollowers&lxm=app.bsky.graph.getFollows&lxm=app.bsky.actor.searchActors&lxm=app.bsky.graph.getLists&lxm=app.bsky.feed.getPosts&lxm=app.bsky.notification.listNotifications&lxm=app.bsky.notification.getUnreadCount&lxm=app.bsky.notification.updateSeen&lxm=app.bsky.notification.putActivitySubscription&lxm=app.bsky.actor.getPreferences&lxm=app.bsky.actor.putPreferences&lxm=app.bsky.graph.getMutes&lxm=app.bsky.graph.getBlocks&lxm=app.bsky.graph.getListMutes&lxm=app.bsky.graph.getListBlocks&lxm=app.bsky.graph.muteActorList&lxm=app.bsky.graph.unmuteActorList&lxm=app.bsky.graph.getList&lxm=app.bsky.graph.getListsWithMembership&lxm=com.atproto.moderation.createReport&lxm=app.bsky.labeler.getServices&lxm=app.bsky.bookmark.createBookmark&lxm=app.bsky.bookmark.deleteBookmark&lxm=app.bsky.bookmark.getBookmarks&lxm=chat.bsky.convo.listConvos&lxm=chat.bsky.convo.getConvo&lxm=chat.bsky.convo.getConvoForMembers&lxm=chat.bsky.convo.getConvoAvailability&lxm=chat.bsky.convo.getMessages&lxm=chat.bsky.convo.sendMessage&lxm=chat.bsky.convo.updateRead&lxm=chat.bsky.convo.updateAllRead&lxm=chat.bsky.convo.acceptConvo&lxm=chat.bsky.convo.leaveConvo&lxm=chat.bsky.convo.muteConvo&lxm=chat.bsky.convo.unmuteConvo&lxm=chat.bsky.convo.deleteMessageForSelf&lxm=chat.bsky.convo.getLog&aud=*",
    ];

    [TestMethod]
    public void PublishedClientMetadataMatchesTheApp()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "web", "euforia-client-metadata.json"))) dir = Path.GetDirectoryName(dir)!;
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "web", "euforia-client-metadata.json")));
        var root = doc.RootElement;
        Assert.AreEqual(OAuthClient.PublicClientId, root.GetProperty("client_id").GetString());
        // Der Anmeldeserver vergleicht jeden Teil wörtlich. Deshalb müssen auch die Teile bereits veröffentlichter Versionen stehen bleiben.
        var allowed = root.GetProperty("scope").GetString()!.Split(' ');
        foreach (var released in ReleasedScopes.Append(OAuthClient.Scope)) Assert.IsEmpty(released.Split(' ').Except(allowed));
        Assert.AreEqual(allowed.Length, allowed.Distinct().Count());
        Assert.AreEqual("native", root.GetProperty("application_type").GetString());
        Assert.AreEqual("http://127.0.0.1/callback", root.GetProperty("redirect_uris")[0].GetString());
    }

    [TestMethod]
    [DoNotParallelize]
    public void AllEuLanguagesHaveNames()
    {
        Assert.HasCount(24, PostLanguages.Available);
        foreach (var ui in new[] { "pl", "de", "en" })
        {
            Texts.Use(ui);
            Assert.HasCount(24, PostLanguages.Available.Select(l => l.Name).Distinct());
        }
        Texts.Use("pl");
        Assert.AreEqual("Angielski", new PostLanguage("en").Name);
        CollectionAssert.AreEqual(new[] { "pl", "de", "en" }, new AppSettings().Languages);
    }

    [TestMethod]
    public void ChatsAreReadLikeBluesky()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            { "cursor": "next", "convos": [
              { "id": "c1", "rev": "1", "unreadCount": 3, "muted": false, "status": "accepted",
                "members": [ { "did": "did:plc:me", "handle": "me.test" }, { "did": "did:plc:tom", "handle": "tom.test", "displayName": "Tom" } ],
                "lastMessage": { "$type": "chat.bsky.convo.defs#messageView", "id": "m1", "rev": "1", "text": "Hallo", "sender": { "did": "did:plc:tom" }, "sentAt": "2026-12-22T10:00:00.000Z" } },
              { "id": "c2", "unreadCount": 2, "muted": true, "status": "accepted", "members": [] },
              { "id": "c3", "unreadCount": 4, "status": "request", "members": [],
                "lastMessage": { "$type": "chat.bsky.convo.defs#deletedMessageView", "id": "m2", "sender": { "did": "did:plc:x" }, "sentAt": "2026-12-22T09:00:00.000Z" } } ] }
            """);
        var (items, cursor) = ChatParser.ParseConversations(json.RootElement);
        Assert.AreEqual("next", cursor);
        Assert.HasCount(3, items);
        Assert.AreEqual("Tom", items[0].Title("did:plc:me"));
        Assert.AreEqual("Hallo", items[0].Last!.Text);
        Assert.AreEqual("did:plc:tom", items[0].Last!.SenderDid);
        Assert.IsTrue(items[1].Muted);
        Assert.IsTrue(items[2].IsRequest);
        Assert.IsTrue(items[2].Last!.Deleted);
        // 3 ungelesene, der stumme Chat zählt nicht, die Anfrage als eine.
        Assert.AreEqual(4, ChatParser.UnreadCount(items));
    }

    [TestMethod]
    public void UnknownChatEntriesAreSkipped()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            { "messages": [ { "$type": "chat.bsky.convo.defs#messageView", "id": "a", "text": "x", "sender": { "did": "d" }, "sentAt": "2026-12-22T10:00:00Z" },
                            { "$type": "chat.bsky.convo.defs#somethingNew", "id": "b" } ] }
            """);
        Assert.AreEqual("a", ChatParser.ParseMessages(json.RootElement).Items.Single().Id);
    }

    [TestMethod]
    public void MissingScopesAreFound()
    {
        Assert.IsEmpty(OAuthClient.MissingScopes("atproto rpc?lxm=a&aud=*", "rpc?lxm=a&aud=*  atproto"));
        Assert.AreEqual("rpc aud=* lxm=b", OAuthClient.MissingScopes("atproto rpc?lxm=a&lxm=b&aud=*", "atproto rpc?lxm=a&aud=*").Single());
    }

    [TestMethod]
    public void GrantedScopesInServerFormAreAccepted()
    {
        var granted = "atproto blob?accept=image%2F*&accept=video%2F* repo?action=create&action=delete&collection=app.bsky.feed.like rpc:app.bsky.feed.getTimeline?aud=*";
        Assert.IsEmpty(OAuthClient.MissingScopes("atproto repo?collection=app.bsky.feed.like&action=create&action=delete blob?accept=image/*&accept=video/* rpc?lxm=app.bsky.feed.getTimeline&aud=*", granted));
        Assert.AreEqual("rpc aud=* lxm=chat.bsky.convo.getLog",
            OAuthClient.MissingScopes("rpc?lxm=app.bsky.feed.getTimeline&lxm=chat.bsky.convo.getLog&aud=*", granted).Single());
    }

    [TestMethod]
    public void LongPostsAreSplitAtGoodPlaces()
    {
        var sentence = "Das ist ein ganz normaler Satz mit ein paar Wörtern darin. ";
        var text = string.Concat(Enumerable.Repeat(sentence, 12)).Trim();
        var parts = LongPosts.Split(text);
        Assert.IsTrue(parts.Count > 1);
        Assert.IsTrue(parts.All(p => Facets.Length(p) <= PostActions.MaxLength));
        Assert.IsTrue(parts.Take(parts.Count - 1).All(p => p.EndsWith('.')), "an Satzenden getrennt");
        Assert.AreEqual(text.Replace(" ", ""), string.Concat(parts).Replace(" ", ""), "nichts geht verloren");
        Assert.AreEqual(1, LongPosts.Split("kurz").Count);
        var paragraphs = LongPosts.Split(new string('a', 200) + "\n\n" + new string('b', 200));
        CollectionAssert.AreEqual(new[] { new string('a', 200), new string('b', 200) }, paragraphs.ToArray());
        Assert.IsTrue(LongPosts.Split(new string('x', 700)).All(p => p.Length <= 300), "ohne Leerzeichen hart getrennt");
    }

    private static Post Piece(string id, string? parent, int second = 0, string did = "me", LongPart? part = null, string? text = null) => new()
    {
        AtUri = "at://x/app.bsky.feed.post/" + id, Cid = id, AuthorDid = did, AuthorName = did, AuthorHandle = did, LongPart = part,
        Parent = parent is null ? null : new("at://x/app.bsky.feed.post/" + parent, parent), Replies = 1,
        CreatedAt = DateTimeOffset.Parse("2026-12-23T10:00:00Z").AddSeconds(second), Text = [new(text ?? id)], Languages = [], WebUri = new("https://bsky.app/"),
    };

    private static string Whole(Post post) => string.Concat(post.FullText.Select(t => t.Text));

    [TestMethod]
    public void LongTextComesBackExactly()
    {
        var sentence = "Zażółć gęślą jaźń, sagte der Übersetzer. ";
        foreach (var text in new[]
        {
            string.Concat(Enumerable.Repeat(sentence, 30)).Trim(),
            string.Join("\n\n", Enumerable.Repeat(string.Concat(Enumerable.Repeat(sentence, 4)).Trim(), 6)),
            string.Join("\n", Enumerable.Repeat(sentence.Trim(), 30)), new string('x', 700),
        })
        {
            var parts = LongPosts.Cut(text);
            Assert.IsTrue(parts.Count is > 1 and <= 10);
            var posts = parts.Select((p, i) => Piece("p" + i, i == 0 ? null : "p" + (i - 1), i * 500, part: new(i + 1, parts.Count, i == 0 ? null : p.Before), text: p.Text)).ToList();
            for (var i = 1; i < posts.Count; i++) Assert.IsTrue(LongPosts.Continues(posts[i - 1], posts[i]));
            Assert.AreEqual(text, Whole(LongPosts.Combine(posts[0], posts[1..])));
        }
    }

    [TestMethod]
    public void ThreadShowsLongPostsAsOne()
    {
        var card = new LinkCard(new("https://example.org"), "Titel", "");
        var thread = LongPosts.Merge(new([Piece("o", null, did: "other")], Piece("a", "o", 0), [
            new(Piece("x", "a", 5, "other"), [new(Piece("x2", "x", 6, "other"), [])]),
            new(Piece("b", "a", 1), [new(Piece("c", "b", 2) with { Card = card }, []), new(Piece("y", "b", 9, "other"), [])]),
            new(Piece("d", "a", 90), []),
        ]));
        Assert.AreEqual("a b", Whole(thread.Post)); // c hat eine Linkkarte, d kam viel später
        CollectionAssert.AreEqual(new[] { "x", "d", "c", "y" }, thread.Replies.Select(r => r.Post.Cid).ToArray());
        Assert.AreEqual("x x2", Whole(thread.Replies[0].Post));
        Assert.AreEqual("at://x/app.bsky.feed.post/a", LongPosts.StartOf(new([Piece("a", "o"), Piece("b", "a", 1)], Piece("c", "b", 2), [])));
        Assert.IsNull(LongPosts.StartOf(new([Piece("o", null, did: "other")], Piece("a", "o"), [])));
    }

    [TestMethod]
    public async Task ListsJoinLongPostsAndLoadOnlyWhatIsMissing()
    {
        var loads = new List<string>();
        Task<PostThread> Load(string uri, CancellationToken ct)
        {
            loads.Add(uri[^1..]);
            if (uri.EndsWith('f')) throw new HttpRequestException();
            return Task.FromResult(new PostThread([], Piece("m", null, part: new(1, 3, null)),
                [new(Piece("m2", "m", part: new(2, 3, "\n")), [new(Piece("m3", "m2", part: new(3, 3, "")), [])])]));
        }
        var page = await LongPosts.JoinAsync(new([
            Piece("a", null), Piece("m", null, part: new(1, 3, null)), Piece("f", null, part: new(1, 2, null)),
            // Profil: alle Teile stehen einzeln in der Liste.
            Piece("p2", "p", 1) with { Replies = 0 }, Piece("p", null),
        ], "next"), Load);
        Assert.AreEqual("a|m\nm2m3|f|p p2", string.Join("|", page.Posts.Select(Whole)));
        CollectionAssert.AreEquivalent(new[] { "m", "f" }, loads);
        Assert.AreEqual("next", page.Cursor);
    }

    [TestMethod]
    public void LongPostCountsOnceForActiveAccounts()
    {
        Post[] posts = [Piece("a", null, part: new(1, 3, null)), Piece("b", "a", 1, part: new(2, 3, " ")), Piece("c", "b", 2, part: new(3, 3, " ")), Piece("d", null, 9)];
        var trends = Trends.From(posts.Select(p => p with { Languages = ["pl"] }), new(), null, posts[0].CreatedAt.AddHours(1));
        Assert.AreEqual(2, trends.Accounts.Single().Posts);
    }

    [TestMethod]
    public async Task LongPostIsMarkedAndDeletedWhole()
    {
        var writer = new FakeWriter();
        var actions = new PostActions(writer);
        var post = await actions.PublishLongAsync([("", "Eins."), ("\n\n", "Zwei.")], "pl", null, new("Ja", "ja.test", null), "did:plc:me");
        Assert.AreEqual("Eins.\n\nZwei.", Whole(post));
        StringAssert.Contains(writer.Created[0].Record, "\"euforiaPart\":{\"index\":1,\"count\":2}");
        StringAssert.Contains(writer.Created[1].Record, "\"euforiaPart\":{\"index\":2,\"count\":2,\"before\":\"\\n\\n\"}");
        await actions.PublishLongAsync([("", "Kurz")], "pl", null, new("Ja", "ja.test", null), "did:plc:me");
        Assert.IsFalse(writer.Created[2].Record.Contains("euforiaPart"));
        await actions.DeleteAsync(post);
        Assert.AreEqual(2, writer.Deletions);
    }

    [TestMethod]
    public void SelfChainsAreNumbered()
    {
        static Post P(string id, string did) => new()
        {
            AtUri = "at://" + did + "/app.bsky.feed.post/" + id, Cid = id, AuthorDid = did, AuthorName = did, AuthorHandle = did,
            CreatedAt = DateTimeOffset.Parse("2026-12-22T10:00:00Z").AddMinutes(id[0]), Text = [], Languages = [], WebUri = new("https://bsky.app/"),
        };
        var thread = new PostThread([], P("a", "me"), [
            new(P("x", "other"), []),
            new(P("b", "me"), [new(P("c", "me"), []), new(P("y", "other"), [])]),
        ]);
        var chain = LongPosts.ChainOf(thread)!;
        Assert.AreEqual(1, chain.Position);
        Assert.AreEqual(3, chain.Count);
        CollectionAssert.AreEqual(new[] { "b", "c" }, chain.Continuation.Select(r => r.Post.Cid).ToArray());
        Assert.IsNull(LongPosts.ChainOf(new PostThread([P("o", "other")], P("a", "me"), [new(P("b", "me"), [])])));
        Assert.AreEqual(2, LongPosts.ChainOf(new PostThread([P("a", "me")], P("b", "me"), []))!.Position);
    }

    [TestMethod]
    public void MentionsAreFoundWhileTyping()
    {
        Assert.AreEqual((0, "donald"), Mentions.At("@donald", 7));
        Assert.AreEqual((6, "scor"), Mentions.At("Hallo @scorpion", 11));
        Assert.AreEqual((7, "a.b-c"), Mentions.At("Zeile1\r@a.b-c", 13));
        Assert.IsNull(Mentions.At("@d", 2));
        Assert.IsNull(Mentions.At("mail@rentenbaer.de", 18));
        Assert.IsNull(Mentions.At("@donald ", 8));
        Assert.IsNull(Mentions.At("", 0));
        Assert.AreEqual(("Hi @donald.test ", 16), Mentions.Insert("Hi @don", 3, "donald.test"));
        Assert.AreEqual(("Hi @donald.test du", 16), Mentions.Insert("Hi @donxx du", 3, "donald.test"));
    }

    [TestMethod]
    public void VideosKeepTheirStream()
    {
        var post = FeedParser.ParsePost(JsonDocument.Parse("""
            {"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},"record":{"text":"Film"},
             "embed":{"$type":"app.bsky.embed.video#view","cid":"v","playlist":"https://video.bsky.app/watch/a/v/playlist.m3u8","aspectRatio":{"width":9,"height":16} } }
            """).RootElement);
        Assert.IsTrue(post.HasVideo);
        Assert.AreEqual("https://video.bsky.app/watch/a/v/playlist.m3u8", post.VideoStream?.ToString());
    }

    [TestMethod]
    public void MiniCardsAreRecognized()
    {
        static Post Card(string link, string tile) => FeedParser.ParsePost(System.Text.Json.JsonDocument.Parse($$"""
            {"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},"indexedAt":"2026-12-22T10:00:00Z",
             "record":{"text":"","createdAt":"2026-12-22T10:00:00Z","embed":{"$type":"app.bsky.embed.external","external":{"uri":"{{link}}","title":"T","description":""{{tile}} } } },
             "embed":{"$type":"app.bsky.embed.external#view","external":{"uri":"{{link}}","title":"Spiel","description":"D"} } }
            """).RootElement);
        Assert.IsTrue(Card("https://tiles.mu.social/profile/did:plc:a/post/1", "").Card!.IsMini);
        Assert.IsTrue(Card("https://mu.social/profile/did:plc:a/post/1", ",\"tile\":{\"uri\":\"at://did:plc:b/ing.dasl.masl/x\",\"cid\":\"c\"}").Card!.IsMini);
        Assert.IsFalse(Card("https://example.org/", "").Card!.IsMini);
    }

    [TestMethod]
    public void ProfileLinksAreHttps()
    {
        Assert.AreEqual("https://example.org/", ProfileLinks.Normalize(" example.org "));
        Assert.AreEqual("https://rentenbaer.de/euforia", ProfileLinks.Normalize("https://rentenbaer.de/euforia"));
        Assert.IsNull(ProfileLinks.Normalize("http://example.org"));
        Assert.IsNull(ProfileLinks.Normalize("localhost"));
        Assert.IsNull(ProfileLinks.Normalize(""));
    }

    [TestMethod]
    public async Task ProfileRepliesStandBelowTheirPosts()
    {
        static Post Make(string id, string author, string? parent = null) => new()
        {
            AtUri = id, Cid = "c", AuthorDid = author, AuthorName = author, AuthorHandle = author, CreatedAt = DateTimeOffset.UnixEpoch.AddHours(id.Length),
            Text = [new(id)], WebUri = new("https://x.test"), Languages = [author == "me" ? "de" : "ja"],
            Parent = parent is null ? null : new(parent, "c"), Root = parent is null ? null : new(parent, "c"),
        };
        var other = Make("o", "other");
        var page = new TimelinePage([Make("p", "me"), Make("r1", "me", "o") with { ThreadParent = other, ThreadRoot = other },
            Make("r2", "me", "o") with { ThreadParent = other }, Make("r3", "me", "weg"),
            Make("r4", "x", "o") with { RepostedBy = new("me", "me") }], null).OnlyReplies();
        CollectionAssert.AreEqual(new[] { "o", "o", "r3" }, page.Posts.Select(p => p.AtUri).ToArray());
        Assert.AreEqual("r1", page.Posts[0].Comments.Single().AtUri);

        // Zwei Antworten auf denselben Beitrag bleiben beide, und es zählt die Sprache der Antwort.
        var timeline = new FilteredTimeline((_, _) => Task.FromResult(page), new AppSettings { Languages = ["de"] });
        Assert.HasCount(3, await timeline.NextAsync());
    }

    [TestMethod]
    public void LikedPostsKeepTheirOrder()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"cursor":"n","records":[{"value":{"subject":{"uri":"at://a/app.bsky.feed.post/2"}}},{"value":{"subject":{"uri":"at://a/app.bsky.feed.generator/x"}}},
            {"value":{"subject":{"uri":"at://a/app.bsky.feed.post/weg"}}},{"value":{}},{"value":{"subject":{"uri":"at://a/app.bsky.feed.post/1"}}}]}
            """);
        var (uris, cursor) = FeedParser.ParseLikes(json.RootElement);
        Assert.HasCount(3, uris);
        Assert.AreEqual("n", cursor);
        static Post Make(string uri) => new() { AtUri = uri, Cid = "c", AuthorDid = "a", AuthorName = "a", AuthorHandle = "a", Text = [], Languages = [], CreatedAt = DateTimeOffset.UnixEpoch, WebUri = new("https://x.test") };
        var page = FeedParser.InOrder([Make("at://a/app.bsky.feed.post/1"), Make("at://a/app.bsky.feed.post/2")], uris, cursor);
        CollectionAssert.AreEqual(new[] { uris[0], uris[2] }, page.Posts.Select(p => p.AtUri).ToArray());
    }

    [TestMethod]
    public void PostsWithMoreThanFourImagesShowThem()
    {
        var items = string.Join(",", Enumerable.Range(1, 5).Select(i =>
            """{"$type":"app.bsky.embed.gallery#viewImage","thumbnail":"https://cdn.test/t%i","fullsize":"https://cdn.test/f%i","alt":"Bild %i","aspectRatio":{"width":3,"height":4}}""".Replace("%i", i.ToString())));
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"posts":[],"feed":[{"post":{"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},
             "record":{"text":"x","createdAt":"2026-12-23T00:00:00Z"},"indexedAt":"2026-12-23T00:00:00Z","embed":{"$type":"app.bsky.embed.gallery#view","items":[%items]}}}]}
            """.Replace("%items", items));
        var images = FeedParser.Parse(json.RootElement).Posts.Single().Images;
        Assert.HasCount(5, images);
        Assert.AreEqual("Bild 5", images[4].Alt);
        Assert.AreEqual("https://cdn.test/t1", images[0].Thumb.AbsoluteUri);
        Assert.AreEqual(0.75, images[0].Ratio);
    }

    [TestMethod]
    public void SeveralImagesAreShownWhole()
    {
        static string Shape(params double[] ratios)
        {
            var areas = ImageLayout.Arrange(ratios, 560);
            for (var i = 0; i < areas.Count; i++)
            {
                Assert.AreEqual(ratios[i], areas[i].Width / areas[i].Height, 0.01);
                Assert.IsLessThanOrEqualTo(560.5, areas[i].X + areas[i].Width);
            }
            return string.Join(" ", areas.Select(a => (a.X > 0 ? "r" : "l") + (a.Y > 0 ? "u" : "o")));
        }
        Assert.IsEmpty(ImageLayout.Arrange([], 560));
        Assert.AreEqual("lo ro", Shape(1.5, 1.5));
        Assert.AreEqual("lo ro", Shape(0.75, 0.75));
        Assert.AreEqual("lo ro ro", Shape(0.75, 0.75, 0.75));
        // Zwei breite übereinander, das hohe daneben.
        Assert.AreEqual("lo lu ro", Shape(1.33, 1.33, 0.75));
        Assert.AreEqual("lo ro lu ru", Shape(1.5, 1.5, 1.5, 1.5));
        Assert.HasCount(10, ImageLayout.Arrange([1, 1, 1, 1, 1, 1, 1, 1, 1, 1], 560));
        Assert.AreEqual(1, ImageLayout.Limit(0));
        Assert.AreEqual(2.5, ImageLayout.Limit(10));
    }

    [TestMethod]
    [DoNotParallelize]
    public void EmojisAreFoundInAllLanguages()
    {
        Assert.HasCount(9, EmojiList.Groups);
        foreach (var query in new[] { "Polska", "polen", "Poland" }) Assert.AreEqual("🇵🇱", EmojiList.Find(query)[0].Text, query);
        foreach (var query in new[] { "czerwone serce", "Rotes Herz", "red heart" }) Assert.AreEqual("❤️", EmojiList.Find(query)[0].Text, query);
        CollectionAssert.AreEqual(EmojiList.Find("Śnieg").ToList(), EmojiList.Find("snieg").ToList());
        Assert.IsNotEmpty(EmojiList.Find("snieg"));
        Assert.IsEmpty(EmojiList.Find("qqqq"));
        Assert.IsEmpty(EmojiList.Find(" "));
        foreach (var emoji in EmojiList.Groups.SelectMany(g => g)) Assert.IsGreaterThan(0, Emojis.CountOnly(emoji.Text), emoji.Text);
    }

    [TestMethod]
    public void EmojisHaveSkinTones()
    {
        var all = EmojiList.Groups.SelectMany(g => g).ToList();
        CollectionAssert.AreEqual(new[] { "👋", "👋🏻", "👋🏼", "👋🏽", "👋🏾", "👋🏿" }, all.Single(e => e.Text == "👋").Tones.ToArray());
        Assert.HasCount(1, all.Single(e => e.Text == "😀").Tones);
        CollectionAssert.AreEqual(new[] { "c", "a", "b" }, EmojiList.Remember(["a", "b", "c"], "c"));
    }

    [TestMethod]
    public void OnlyEmojisAreShownLarger()
    {
        foreach (var (text, count) in new[] { ("😊🤗🤫", 3), ("❤️", 1), ("❤", 1), (" 👍🏽 \n👨‍👩‍👧 ", 2), ("🇵🇱🇪🇺", 2), ("1️⃣", 1), ("⭐☕", 2), ("🏴󠁧󠁢󠁷󠁬󠁳󠁿", 1),
            ("", 0), ("  ", 0), ("😊!", 0), ("ok 😊", 0), ("12", 0), ("#", 0), ("→", 0), (":)", 0), ("❤︎", 0) })
            Assert.AreEqual(count, Emojis.CountOnly(text), text);
        Assert.AreEqual((48.0, 28.0, null), (Emojis.FontSize("😊🤗🤫"), Emojis.FontSize("😊🤗🤫😎"), Emojis.FontSize("Hej 😊")));
    }

    [TestMethod]
    public void AlertsShowOnlyWhatIsNew()
    {
        static DateTimeOffset At(int minute) => new(2026, 12, 25, 10, minute, 0, TimeSpan.Zero);
        static Actor A(string name, int minute) => new("did:plc:" + name, name, name + ".test", null) { At = At(minute) };
        const string mine = "at://did:plc:me/app.bsky.feed.post/1";
        Notification[] items =
        [
            new() { Reason = "reply", Authors = [A("jan", 9)], PostUri = "at://did:plc:jan/app.bsky.feed.post/2", Text = "Cześć!", At = At(9) },
            new() { Reason = "like", Authors = [A("anna", 8), A("ewa", 3)], SubjectUri = mine, At = At(8) },
            new() { Reason = "follow", Authors = [A("ola", 7)], At = At(7), IsRead = true },
            new() { Reason = "follow", Authors = [A("piotr", 2)], At = At(2) },
        ];
        Assert.AreEqual("jan|odpowiada na Twój wpis:\nCześć!|euforia://profile/did:plc:jan/post/2\nanna|polubił(a) Twój wpis|euforia://profile/did:plc:me/post/1",
            string.Join("\n", Alerts.ForNotifications(items, At(5)).Select(a => $"{a.Title}|{a.Text}|{a.Link}")));
        Assert.IsEmpty(Alerts.ForNotifications(items, At(9)));
        Notification[] many = [.. Enumerable.Range(1, 5).Select(i => new Notification { Reason = "follow", Authors = [A("a" + i, 9)], At = At(9) })];
        Assert.AreEqual(("Powiadomienia: 5 nowych", AppLinks.Notifications), (Alerts.ForNotifications(many, At(5)).Single().Text, Alerts.ForNotifications(many, At(5))[0].Link));

        static Profile P(string name) => new(name, name + ".test", null) { Did = "did:plc:" + name };
        static Conversation C(string id, string sender, int minute, int unread = 1, params string[] more) =>
            new(id, [P("me"), P("tomek"), .. more.Select(P)]) { Unread = unread, Last = new("m", "did:plc:" + sender, "Hej", At(minute)) };
        Conversation[] chats = [C("c1", "tomek", 9), C("c2", "me", 9), C("c3", "tomek", 9, 0), C("c4", "tomek", 4), C("c5", "tomek", 9) with { Muted = true }, C("c6", "ewa", 9, 1, "ewa"), new("c7", [P("me")]) { Unread = 1 }];
        Assert.AreEqual("tomek|Hej|euforia://chat/c1\ntomek i ewa|ewa: Hej|euforia://chat/c6",
            string.Join("\n", Alerts.ForChats(chats, "did:plc:me", At(5)).Select(a => $"{a.Title}|{a.Text}|{a.Link}")));
    }

    [TestMethod]
    public void AppLinksAcceptOnlyWhatTheyShould()
    {
        Assert.AreEqual((AppLinks.Kind.Profile, "rentenbaer.de"), AppLinks.Parse("euforia://profile/rentenbaer.de"));
        Assert.AreEqual((AppLinks.Kind.Post, "at://jagani.eurosky.social/app.bsky.feed.post/3n4abc"), AppLinks.Parse("euforia://profile/jagani.eurosky.social/post/3n4abc"));
        Assert.AreEqual((AppLinks.Kind.Hashtag, "Święta"), AppLinks.Parse("euforia://hashtag/%C5%9Awi%C4%99ta"));
        Assert.AreEqual((AppLinks.Kind.Notifications, ""), AppLinks.Parse(AppLinks.Notifications));
        Assert.AreEqual((AppLinks.Kind.Chats, ""), AppLinks.Parse(AppLinks.Chats + "/"));
        Assert.AreEqual((AppLinks.Kind.Chat, "3kx2abc"), AppLinks.Parse(AppLinks.ToChat("3kx2abc")));
        Assert.AreEqual((AppLinks.Kind.Post, "at://did:plc:ooensn4mr5mhznzypvxelfa3/app.bsky.feed.post/3n4"), AppLinks.Parse(AppLinks.ToPost("at://did:plc:ooensn4mr5mhznzypvxelfa3/app.bsky.feed.post/3n4")));
        Assert.IsNull(AppLinks.ToPost("at://did:plc:a/app.bsky.graph.list/3"));
        foreach (var bad in new[] { null, "", "euforia://", "euforia://chat/", "euforia://chat/a/b", "https://profile/rentenbaer.de", "euforia://profile/", "euforia://profile/a b.de", "euforia://profile/x.de/../y",
            "euforia://settings", "euforia://hashtag/", "euforia://hashtag/a%20b", "euforia://hashtag/a%2Fb", "euforia://profile/did:web:x/other" })
            Assert.IsNull(AppLinks.Parse(bad), bad);
    }

    [TestMethod]
    public void SearchTabsGetTheRightQuery()
    {
        Assert.AreEqual(SearchTab.Hashtags, SearchQuery.TabFor("#Europa"));
        Assert.AreEqual(SearchTab.People, SearchQuery.TabFor("@jagani"));
        Assert.IsNull(SearchQuery.TabFor("jagani"));
        Assert.AreEqual("jagani", SearchQuery.For(SearchTab.People, "@jagani"));
        Assert.AreEqual("#jagani", SearchQuery.For(SearchTab.Hashtags, "jagani"));
        Assert.AreEqual("#GrünerTee", SearchQuery.For(SearchTab.Hashtags, "Grüner Tee"));
        Assert.AreEqual("from:a.de #tee", SearchQuery.For(SearchTab.Hashtags, "from:a.de tee"));
        Assert.AreEqual("a.de", SearchQuery.For(SearchTab.People, "from:a.de tee"));
        Assert.AreEqual("", SearchQuery.For(SearchTab.Hashtags, "from:a.de "));
        Assert.AreEqual("Grüner Tee", SearchQuery.For(SearchTab.Posts, " Grüner Tee "));
    }

    [TestMethod]
    public void PeopleAreMergedAndKnowTheRelation()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"cursor":"c","followers":[{"did":"did:plc:a","handle":"a.de","viewer":{"following":"at://x"}},{"did":"did:plc:b","handle":"b.de"}]}
            """);
        var page = PeoplePage.Parse(json.RootElement, "followers");
        Assert.AreEqual("c", page.Cursor);
        Assert.IsTrue(page.People[0].KnowsRelation && page.People[0].YouFollow);
        Assert.IsFalse(page.People[1].KnowsRelation);
        using var likes = JsonDocument.Parse("""{"cursor":"c","likes":[{"actor":{"did":"did:plc:l","handle":"l.de","displayName":"Lena"}},{"createdAt":"x"}]}""");
        var liked = PeoplePage.ParseLikes(likes.RootElement);
        Assert.AreEqual("Lena", liked.People.Single().Name);
        Assert.AreEqual("c", liked.Cursor);

        var merged = PeoplePage.Merge([new("J", "j.de", null) { Did = "did:plc:j" }, new("A", "a.de", null) { Did = "did:plc:a" }], page.People);
        CollectionAssert.AreEqual(new[] { "did:plc:j", "did:plc:a", "did:plc:b" }, merged.Select(p => p.Did).ToArray());
        Assert.IsTrue(merged[1].YouFollow);
    }

    [TestMethod]
    public void FeedsReceiveRatings()
    {
        using var feed = System.Text.Json.JsonDocument.Parse("""
            {"feed":[{"post":{"uri":"at://did:plc:a/app.bsky.feed.post/1","cid":"c","author":{"did":"did:plc:a","handle":"a.test"},
            "record":{"text":"Hallo","createdAt":"2026-12-27T10:00:00Z"},"indexedAt":"2026-12-27T10:00:00Z"},"feedContext":"ctx","reqId":"r1"}]}
            """);
        var post = FeedParser.Parse(feed.RootElement).Posts.Single() with { FeedUri = "at://did:plc:f/app.bsky.feed.generator/x" };
        var body = FeedRating.Body(post, more: false);
        Assert.AreEqual("at://did:plc:f/app.bsky.feed.generator/x", (string?)body["feed"]);
        var rating = body["interactions"]![0]!;
        Assert.AreEqual(post.AtUri, (string?)rating["item"]);
        Assert.AreEqual("app.bsky.feed.defs#requestLess", (string?)rating["event"]);
        Assert.AreEqual("ctx", (string?)rating["feedContext"]);
        Assert.AreEqual("r1", (string?)rating["reqId"]);
        var plain = FeedRating.Body(post with { FeedContext = null, FeedRequest = null }, more: true)["interactions"]![0]!;
        Assert.AreEqual("app.bsky.feed.defs#requestMore", (string?)plain["event"]);
        Assert.HasCount(2, plain.AsObject());

        using var accepts = System.Text.Json.JsonDocument.Parse("""{"feeds":[{"did":"did:web:f.test","acceptsInteractions":true}]}""");
        using var refuses = System.Text.Json.JsonDocument.Parse("""{"feeds":[{"did":"did:web:f.test"}]}""");
        Assert.AreEqual("did:web:f.test", FeedRating.ServiceOf(accepts.RootElement));
        Assert.IsNull(FeedRating.ServiceOf(refuses.RootElement));
    }

    [TestMethod]
    public void StarterPacksAreRead()
    {
        using var all = System.Text.Json.JsonDocument.Parse("""
            {"starterPacks":[{"uri":"at://p/1","creator":{"did":"did:plc:c","handle":"c.test"},"record":{"name":" Paket ","list":"at://l/1"}},
            {"uri":"at://p/2","creator":{"did":"did:plc:c","handle":"c.test"},"record":{"name":"ohne Liste"}}]}
            """);
        var pack = StarterPack.ParseAll(all.RootElement).Single();
        Assert.AreEqual("Paket", pack.Name);
        Assert.IsNull(pack.Count);

        using var one = System.Text.Json.JsonDocument.Parse("""
            {"starterPack":{"uri":"at://p/1","creator":{"did":"did:plc:c","handle":"c.test"},"record":{"name":"Paket","description":"Text","list":"at://l/1"},
            "list":{"uri":"at://l/1","listItemCount":42},"feeds":[{"uri":"at://f/1","displayName":"F","creator":{"did":"did:plc:c","handle":"c.test"}}]}}
            """);
        var full = StarterPack.ParseOne(one.RootElement)!;
        Assert.AreEqual(42, full.Count);
        Assert.HasCount(1, full.Feeds);

        using var list = System.Text.Json.JsonDocument.Parse("""{"cursor":"n","items":[{"subject":{"did":"did:plc:a","handle":"a.test"}},{}]}""");
        var page = PeoplePage.ParseList(list.RootElement);
        Assert.AreEqual("did:plc:a", page.People.Single().Did);
        Assert.AreEqual("n", page.Cursor);

        Profile P(string did) => new(did, did, null) { Did = did };
        var missing = StarterPack.ToFollow([P("own"), P("a"), P("a"), P("b") with { FollowUri = "x" }, P("c") with { BlockUri = "x" }, P("d") with { IsMuted = true }, P("e")], "own");
        CollectionAssert.AreEqual(new[] { "a", "e" }, missing.Select(p => p.Did).ToArray());
    }

    [TestMethod]
    public void OlderSignInStillSuffices()
    {
        static Session With(string? scope) => new()
        {
            Did = "did:plc:a", Handle = "a.test", Scope = scope, Pds = new("https://pds.test"), TokenEndpoint = new("https://pds.test"),
            DpopKey = "", AccessToken = "", RefreshToken = "", ExpiresAt = DateTimeOffset.MaxValue,
        };
        var old = OAuthClient.Scope.Replace("lxm=app.bsky.graph.getFollowers&lxm=app.bsky.graph.getFollows&lxm=app.bsky.actor.searchActors&", "").Replace(" rpc:app.bsky.feed.sendInteractions?aud=*", "");
        Assert.AreNotEqual(OAuthClient.Scope, old);
        Assert.IsTrue(OAuthClient.Suffices(With(old)));
        Assert.IsFalse(OAuthClient.Allows(With(old), "app.bsky.graph.getFollowers"));
        Assert.IsTrue(OAuthClient.Allows(With(OAuthClient.Scope), "app.bsky.graph.getFollowers"));
        Assert.IsFalse(OAuthClient.Allows(With(old), "app.bsky.feed.sendInteractions"));
        Assert.IsTrue(OAuthClient.Allows(With(OAuthClient.Scope), "app.bsky.feed.sendInteractions"));
        Assert.IsTrue(OAuthClient.Suffices(With(ReleasedScopes[^1])));
        Assert.IsFalse(OAuthClient.Suffices(With(old.Replace("&lxm=app.bsky.feed.searchPosts", ""))));
        Assert.IsFalse(OAuthClient.Suffices(With(null)));
    }

    [TestMethod]
    public void ScopeIsWellFormed()
    {
        // Jeder Bestandteil hat die Form name=wert, ohne verirrte Gleichheitszeichen.
        foreach (var atom in OAuthClient.MissingScopes(OAuthClient.Scope, ""))
            foreach (var part in atom.Split(' ').Skip(1))
                Assert.AreEqual(1, part.Count(c => c == '='), atom);
        Assert.Contains("rpc aud=* lxm=chat.bsky.convo.sendMessage", OAuthClient.MissingScopes(OAuthClient.Scope, ""));
    }

    [TestMethod]
    public async Task PostCanHaveSeveralLanguages()
    {
        var writer = new FakeWriter();
        await new PostActions(writer).PublishAsync("Hej", "pl,de", null, new("Ja", "ja.test", null), "did:plc:me");
        StringAssert.Contains(writer.Record, "\"langs\":[\"pl\",\"de\"]");
        Assert.AreEqual("pl de en", string.Join(" ", PostLanguages.Split("pl,de,pl,en,fr")));
        Assert.AreEqual(0, PostLanguages.Split("").Count);
    }

    [TestMethod]
    public void NewsMixesLanguagesAndOutlets()
    {
        var now = DateTimeOffset.Parse("2026-12-23T12:00:00Z");
        Post P(string outlet, string title, int minutesAgo) => new()
        {
            AtUri = $"at://{outlet}/app.bsky.feed.post/{title}", Cid = "c", WebUri = new("https://bsky.app"), AuthorDid = outlet, AuthorName = outlet, AuthorHandle = outlet,
            CreatedAt = now.AddMinutes(-minutesAgo), Languages = [], Text = [new("Text")], Card = title == "" ? null : new(new("https://example.org/" + title), title, ""),
        };
        var settings = new AppSettings { Languages = ["pl", "fr", "de"], HiddenPosts = ["at://zeit.de/app.bsky.feed.post/weg"] };
        var groups = News.ForColumn(settings);
        Assert.AreEqual(2, groups.Count); // für Französisch gibt es noch keine Medien
        var picked = News.Pick(groups,
        [
            P("spiegel.de", "s1", 1), P("spiegel.de", "s2", 2), P("spiegel.de", "s3", 3), P("zeit.de", "z1", 50), P("zeit.de", "weg", 1),
            P("wyborcza.pl", "", 1), P("wyborcza.pl", "w1", 20), P("wyborcza.pl", "alt", 60 * 25), P("onet.pl", "o1", 10), P("fremd.de", "f1", 1),
        ], settings, now);
        Assert.AreEqual("o1, s1, w1, z1, s2", string.Join(", ", picked.Select(h => h.Title)));
        Assert.AreEqual(0, News.ForColumn(new AppSettings { Languages = [] }).Count);
    }

    [TestMethod]
    public async Task NewsReaderMixesOutletsByTime()
    {
        var start = DateTimeOffset.Parse("2026-12-23T12:00:00Z");
        Post P(string outlet, int minutesAgo, string? title = null) => new()
        {
            AtUri = $"{outlet}{minutesAgo}", Cid = "c", WebUri = new("https://bsky.app"), AuthorDid = outlet, AuthorName = outlet, AuthorHandle = outlet,
            CreatedAt = start.AddMinutes(-minutesAgo), Languages = [], Text = [], Card = title is null ? null : new(new("https://example.org"), title, ""),
        };
        // a veröffentlicht viel, b wenig, c ist ausgefallen.
        Task<TimelinePage> Load(string outlet, string? cursor, CancellationToken ct) => (outlet, cursor) switch
        {
            ("a", null) => Task.FromResult(new TimelinePage([P("a", 900) with { IsPinned = true }, P("a", 1, "x"), P("a", 3, "x"), P("a", 5)], "2")),
            ("a", "2") => Task.FromResult(new TimelinePage([P("a", 7), P("a", 9) with { Parent = new("p", "c") }], null)),
            ("b", null) => Task.FromResult(new TimelinePage([P("b", 2), P("b", 6), P("b", 8)], null)),
            _ => throw new EUforiaException("weg"),
        };
        var reader = new NewsReader(["a", "b", "c"], Load, () => new());
        var first = await reader.NextAsync();
        Assert.AreEqual("a1 b2 a5", string.Join(" ", first.Posts.Select(p => p.AtUri)));
        Assert.IsNotNull(first.Cursor);
        var second = await reader.NextAsync();
        Assert.AreEqual("b6 a7 b8", string.Join(" ", second.Posts.Select(p => p.AtUri)));
        await Assert.ThrowsExactlyAsync<EUforiaException>(() => new NewsReader(["c"], Load, () => new()).NextAsync());
        CollectionAssert.AreEqual(new[] { "pl", "de" }, News.LanguagesOf(["pl", "fr", "de"]).ToArray());
        Assert.IsEmpty(News.OutletsFor(["fr"], new()));
    }

    [TestMethod]
    public void NewsOutletsCanBeChosen()
    {
        var settings = new AppSettings { Languages = ["pl"] };
        var outlets = News.AllFor("pl");
        Assert.AreEqual("wyborcza.pl onet.pl wyborcza.biz", string.Join(" ", News.OutletsFor(["pl"], settings)));
        settings = News.Choose(settings, outlets[0], false);
        Assert.AreEqual("onet.pl wyborcza.biz", string.Join(" ", News.OutletsFor(["pl"], settings)));
        Assert.AreEqual("onet.pl", string.Join(" ", News.ForColumn(settings).Single()));
        // Ohne allgemeine Quelle rückt die übrige in die rechte Spalte nach, ohne jede bleibt sie leer.
        settings = News.Choose(settings, outlets[1], false);
        Assert.AreEqual("wyborcza.biz", string.Join(" ", News.ForColumn(settings).Single()));
        Assert.IsEmpty(News.ForColumn(News.Choose(settings, outlets[2], false)));
        // Wieder angehakt gilt die Voreinstellung.
        settings = News.Choose(News.Choose(settings, outlets[0], true), outlets[1], true);
        Assert.IsEmpty(settings.NewsOutlets);
        // Satire kommt nur auf Wunsch.
        Assert.DoesNotContain("der-postillon.com", News.OutletsFor(["de"], settings));
        Assert.Contains("der-postillon.com", News.OutletsFor(["de"], News.Choose(settings, News.AllFor("de").Single(o => o.Handle == "der-postillon.com"), true)));
        var json = System.Text.Json.JsonSerializer.Serialize(News.Choose(settings, outlets[0], false));
        Assert.IsFalse(System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!.NewsOutlets["wyborcza.pl"]);
    }

    [TestMethod]
    public void TopicsOpenTheirFeedAndRespectMutedWords()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"trends":[
              {"displayName":"Boxing Day football","description":"Old matches.","link":"/profile/did:plc:x/feed/abc","postCount":449},
              {"displayName":"Without feed","link":"/search?q=x","postCount":5},
              {"displayName":"Odd link","link":"/profile/did:plc:x/feed/abc?y=1"},
              {"link":"/profile/did:plc:x/feed/def"}]}
            """);
        var topic = Topic.Parse(json.RootElement).Single();
        Assert.AreEqual(new Topic("Boxing Day football", "Old matches.", "at://did:plc:x/app.bsky.feed.generator/abc", 449), topic);

        AppSettings Muting(string word, bool tagsOnly = false) => new() { MutedWords = [new(word, tagsOnly, null, "1")] };
        Assert.IsTrue(topic.IsMuted(Muting("FOOTBALL"), DateTimeOffset.UtcNow));
        Assert.IsTrue(topic.IsMuted(Muting("matches"), DateTimeOffset.UtcNow));
        Assert.IsFalse(topic.IsMuted(Muting("foot"), DateTimeOffset.UtcNow));
        Assert.IsFalse(topic.IsMuted(Muting("football", tagsOnly: true), DateTimeOffset.UtcNow));
        Assert.IsFalse(topic.IsMuted(new(), DateTimeOffset.UtcNow));
    }

    [TestMethod]
    public void WeatherAndPlacesAreParsed()
    {
        var places = WeatherPlace.Parse(JsonDocument.Parse("""{"results":[{"name":"Hamburg","latitude":53.55,"longitude":9.99,"country":"Deutschland","admin1":"Hamburg"},{"name":"Łeba","latitude":54.76,"longitude":17.55,"country":"Polska","admin1":"Pomorskie"}]}""").RootElement);
        Assert.AreEqual("Hamburg, Deutschland | Łeba, Pomorskie, Polska", string.Join(" | ", places));
        Assert.IsEmpty(WeatherPlace.Parse(JsonDocument.Parse("""{"generationtime_ms":1}""").RootElement));
        var weather = Weather.Parse(JsonDocument.Parse("""{"current":{"temperature_2m":-0.4,"weather_code":3,"is_day":0},"hourly":{"time":["2026-12-26T13:00"],"weather_code":[3],"temperature_2m":[1.5],"precipitation_probability":[null],"is_day":[1]},"daily":{"time":["2026-12-26","2026-12-27"],"weather_code":[80,71],"temperature_2m_max":[10.5,1],"temperature_2m_min":[7.9,-4.6],"precipitation_probability_max":[30,48],"wind_speed_10m_max":[20.2,30.2]}}""").RootElement);
        Assert.AreEqual(("0°", 3, false), (Weather.Degrees(weather.Temperature), weather.Code, weather.IsDay));
        Assert.AreEqual(new WeatherDay(new(2026, 12, 27), 71, 1, -4.6, 48, 30.2), weather.Days[1]);
        Assert.AreEqual(new WeatherHour(new(2026, 12, 26, 13, 0, 0), 3, 1.5, 0, true), weather.Hours.Single());
        Assert.AreEqual("−5°", Weather.Degrees(weather.Days[1].Min));
    }

    [TestMethod]
    public void TrendsCountTagsAndActiveAccounts()
    {
        var now = DateTimeOffset.Parse("2026-12-22T12:00:00Z");
        var n = 0;
        Post P(string author, string lang, int hoursAgo, params string[] tags) => new()
        {
            AtUri = $"at://{author}/app.bsky.feed.post/{n++}", Cid = "c", WebUri = new("https://bsky.app"), AuthorDid = author, AuthorName = author, AuthorHandle = author + ".test",
            CreatedAt = now.AddHours(-hoursAgo), Languages = [lang], Text = [new("Text "), .. tags.Select(t => new TextSegment("#" + t, Tag: t))],
        };
        var settings = new AppSettings { Languages = ["de", "pl"] };
        var trends = Trends.From(
        [
            P("a", "de", 1, "Ostsee"), P("b", "pl", 2, "ostsee", "Kraków"), P("a", "de", 3, "Kraków"),
            P("c", "de", 30, "Ostsee"),        // zu alt
            P("d", "fr", 1, "Ostsee", "Paris"), // andere Sprache
            P("e", "de", 1, "Allein"), P("e", "de", 2, "Allein", "Zweiter"), // nur ein Konto: füllt auf, aber nur einmal
            P("me", "de", 1, "Ostsee"),        // eigener Beitrag
        ], settings, "me", now);
        Assert.AreEqual("Kraków:2, Ostsee:2, Allein:2", string.Join(", ", trends.Tags.Select(t => $"{t.Tag}:{t.Posts}")));
        Assert.AreEqual("a:2, e:2", string.Join(", ", trends.Accounts.Select(a => $"{a.Did}:{a.Posts}")));
    }

    [TestMethod]
    public void SessionListKeepsOneSessionPerAccount()
    {
        Session S(string did, string token) => new()
        {
            Did = did, Handle = did + ".test", Scope = OAuthClient.Scope, Pds = new("https://pds.test"), TokenEndpoint = new("https://pds.test"),
            DpopKey = "", AccessToken = token, RefreshToken = "", ExpiresAt = DateTimeOffset.MaxValue,
        };
        var list = new SessionList().With(S("a", "1")).With(S("b", "1")).With(S("a", "2"));
        Assert.HasCount(2, list.Sessions);
        Assert.AreEqual("a", list.Active);
        Assert.AreEqual("2", list.Current!.AccessToken);
        var rest = list.Without("a");
        Assert.IsNull(rest.Current);
        Assert.AreEqual("b", rest.Sessions.Single().Did);
        Assert.AreEqual("b", list.Without("x").With(S("b", "3")).Current!.Did);
    }

    [TestMethod]
    public void GifsLikeBluesky()
    {
        const string json = """
            {"result":true,"data":{"has_next":true,"data":[
              {"type":"ad","file":{}},
              {"type":"gif","title":"Kot","file":{
                "md":{"gif":{"url":"https://static.klipy.com/ii/a/b/GIF1.gif","width":220,"height":229},
                      "mp4":{"url":"https://static.klipy.com/ii/a/b/MP4x.mp4"},"webm":{"url":"https://static.klipy.com/ii/a/b/WEBMy.webm"},
                      "jpg":{"url":"https://static.klipy.com/ii/a/b/still.jpg"}},
                "sm":{"gif":{"url":"https://static.klipy.com/ii/a/b/small.gif","width":100,"height":104}}}}]}}
            """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var (items, hasNext) = GifSearch.Parse(doc.RootElement);
        Assert.IsTrue(hasNext);
        Assert.HasCount(1, items);
        var card = items[0].ToLinkDraft("");
        Assert.AreEqual("https://static.klipy.com/ii/a/b/GIF1.gif?hh=229&ww=220&mp4=MP4x&webm=WEBMy", card.Uri);
        Assert.AreEqual("ALT: Kot", card.Description);
        Assert.AreEqual("Alt: Mruczący kot", items[0].ToLinkDraft(" Mruczący kot ").Description);
        Assert.IsNotNull(Players.FindGif(new Uri(card.Uri)));
    }

    [TestMethod]
    public void LinkCardsReadOpenGraph()
    {
        const string html = """
            <html><head><title>Fallback</title>
            <meta content="Ein &amp; Titel" property="og:title">
            <meta name='description' content='  Kurz
              beschrieben '>
            <meta property="og:image" content="/bild.jpg" /></head></html>
            """;
        var card = LinkCards.Parse(html, "https://www.example.org/a", new Uri("https://www.example.org/a/b"))!;
        Assert.AreEqual("Ein & Titel", card.Title);
        Assert.AreEqual("Kurz beschrieben", card.Description);
        Assert.AreEqual("https://www.example.org/bild.jpg", card.ImageUrl);
        Assert.AreEqual("example.org", card.Domain);
        Assert.AreEqual("Fallback", LinkCards.Parse("<title> Fallback </title>", "https://x.org", new Uri("https://x.org"))!.Title);
        Assert.IsNull(LinkCards.Parse("<p>nichts</p>", "https://x.org", new Uri("https://x.org")));
        Assert.AreEqual("https://a.org/x", LinkCards.FirstLink("Siehe https://a.org/x. Und #tag"));
    }

    [TestMethod]
    public void VideoCardsReadOEmbed()
    {
        const string link = "https://www.youtube.com/live/abc";
        using var json = System.Text.Json.JsonDocument.Parse("""{"title":" Ein  Video ","author_name":"Kanal","thumbnail_url":"https://i.ytimg.com/vi/abc/hqdefault.jpg"}""");
        Assert.AreEqual(new LinkDraft(link, "Ein Video", "Kanal", "https://i.ytimg.com/vi/abc/hqdefault.jpg"), LinkCards.ParseOEmbed(json.RootElement, link));
        using var empty = System.Text.Json.JsonDocument.Parse("{}");
        Assert.IsNull(LinkCards.ParseOEmbed(empty.RootElement, link));
        Assert.IsTrue(LinkCards.IsConsentPage(new("https://consent.youtube.com/m?continue=x")));
        Assert.IsFalse(LinkCards.IsConsentPage(new(link)));
    }

    [TestMethod]
    public void DraftPreviewShowsTheFirstLine()
    {
        Assert.AreEqual("Erste Zeile", new Draft("  Erste Zeile\rZweite", "de", DateTime.Now).Preview);
        var preview = new Draft(new string('x', 100), "de", DateTime.Now).Preview;
        Assert.IsTrue(preview.Length <= 58 && preview.EndsWith('…'));
    }

    [TestMethod]
    public void ContentFiltersFollowTheAccount()
    {
        using var json = System.Text.Json.JsonDocument.Parse("""
            {"preferences":[{"$type":"app.bsky.actor.defs#adultContentPref","enabled":true},
            {"$type":"app.bsky.actor.defs#contentLabelPref","label":"nudity","visibility":"warn"},
            {"$type":"app.bsky.actor.defs#contentLabelPref","label":"porn","visibility":"hide","labelerDid":"did:plc:other"},
            {"$type":"app.bsky.actor.defs#savedFeedsPrefV2","items":[]}]}
            """);
        var filters = ContentFilters.Parse(json.RootElement);
        Assert.AreEqual(LabelMode.Warn, filters.ModeFor(["nudity"]));
        Assert.AreEqual(LabelMode.Hide, filters.ModeFor(["nudity", "porn"]), "strictest wins");
        Assert.AreEqual(LabelMode.Show, filters.ModeFor([]));
        Assert.AreEqual(LabelMode.Hide, (filters with { AdultContent = false }).ModeFor(["nudity"]), "no consent hides");
        var put = (filters with { Graphic = LabelMode.Hide }).Apply(json.RootElement).ToJsonString();
        StringAssert.Contains(put, "savedFeedsPrefV2");
        StringAssert.Contains(put, "did:plc:other");
        StringAssert.Contains(put, "\"label\":\"graphic-media\",\"visibility\":\"hide\"");
        Assert.AreEqual(1, System.Text.RegularExpressions.Regex.Count(put, "adultContentPref"));
    }

    [TestMethod]
    public void NotificationsAreGrouped()
    {
        static string N(string reason, string who, string? subject = null, bool read = false) =>
            "{\"uri\":\"at://did:plc:" + who + "/app.bsky.feed.post/" + who + reason + "\",\"reason\":\"" + reason + "\",\"isRead\":" + (read ? "true" : "false")
            + ",\"indexedAt\":\"2026-12-22T10:00:00Z\"," + (subject is null ? "" : "\"reasonSubject\":\"" + subject + "\",")
            + "\"author\":{\"did\":\"did:plc:" + who + "\",\"handle\":\"" + who + ".test\",\"displayName\":\"" + who + "\"}}";
        const string mine = "at://did:plc:me/app.bsky.feed.post/1";
        var page = NotificationParser.Parse(JsonDocument.Parse($$"""
            {"cursor":"c","notifications":[{{N("like", "anna", mine)}},{{N("reply", "jan")}},{{N("like", "ewa", mine, read: true)}},{{N("like", "anna", mine)}},{{N("follow", "ola")}},{{N("follow", "piotr")}},{{N("weird", "x")}}]}
            """).RootElement);
        Assert.AreEqual("like:anna,ewa:False|reply:jan:False|follow:ola,piotr:False",
            string.Join("|", page.Items.Select(n => $"{n.Reason}:{string.Join(",", n.Authors.Select(a => a.Name))}:{n.IsRead}")));
        Assert.AreEqual(("c", mine, "at://did:plc:jan/app.bsky.feed.post/janreply"), (page.Cursor, page.Items[0].SubjectUri, page.Items[1].PostUri));
        CollectionAssert.AreEqual(new[] { mine, "at://did:plc:jan/app.bsky.feed.post/janreply" }, NotificationParser.PostsToLoad(page.Items).ToArray());
    }

    [TestMethod]
    public void WhoCountsOthersInPolish()
    {
        Assert.AreEqual("Anna", Texts.Who(["Anna"]));
        Assert.AreEqual("Anna i Jan", Texts.Who(["Anna", "Jan"]));
        Assert.AreEqual("Anna i 3 inne osoby", Texts.Who(["Anna", "B", "C", "D"]));
        Assert.AreEqual("Anna i 5 innych osób", Texts.Who(["Anna", "B", "C", "D", "E", "F"]));
        Assert.AreEqual("Anna i 12 innych osób", Texts.Who(["Anna", .. Enumerable.Repeat("x", 12)]));
        Assert.AreEqual("Anna i 22 inne osoby", Texts.Who(["Anna", .. Enumerable.Repeat("x", 22)]));
    }

    [TestMethod]
    public void ProfileKnowsWhetherOneMaySubscribe()
    {
        var profile = FeedParser.ParseProfile(JsonDocument.Parse("""
            {"did":"did:plc:a","handle":"a.test","viewer":{"following":"at://f","activitySubscription":{"post":true,"reply":false}},"associated":{"activitySubscription":{"allowSubscriptions":"mutuals"}}}
            """).RootElement);
        Assert.AreEqual(("did:plc:a", true, false, ActivitySubscription.Posts, true), (profile.Did, profile.YouFollow, profile.FollowsYou, profile.Subscription, profile.CanSubscribe));
        Assert.IsFalse((profile with { Subscription = ActivitySubscription.None }).CanSubscribe);
    }

    [TestMethod]
    public async Task PostWithoutLanguageHasNoLangs()
    {
        var writer = new FakeWriter();
        await new PostActions(writer).PublishAsync("Hej", "", null, new("Ja", "ja.test", null), "did:plc:me");
        Assert.AreEqual("""{"text":"Hej"}""", writer.Record);
    }

    [TestMethod]
    public async Task VideoIsEmbeddedWithRatioAndAlt()
    {
        var writer = new FakeWriter();
        var video = new VideoUpload(() => new MemoryStream(), "video/quicktime", 1080, 1920, " Kot ");
        await new PostActions(writer).PublishAsync("Film", "pl", null, new("Ja", "ja.test", null), "did:plc:me", video: video);
        Assert.AreEqual("video/quicktime", writer.Uploads.Single());
        StringAssert.Contains(writer.Record, """
            "embed":{"$type":"app.bsky.embed.video","video":{"$type":"blob","mimeType":"video/mp4"},"alt":"Kot","aspectRatio":{"width":1080,"height":1920}}
            """);
    }

    private sealed class Steps : IProgress<PublishStep>
    {
        public List<PublishStep> All { get; } = [];
        public void Report(PublishStep value) => All.Add(value);
    }

    [TestMethod]
    public async Task PublishingReportsEachStep()
    {
        var steps = new Steps();
        var image = new ImageUpload([1], "image/jpeg", 1, 1, "");
        await new PostActions(new FakeWriter()).PublishAsync("Zwei Bilder", "de", null, new("Ich", "ich.test", null), "did:plc:me", [image, image], progress: steps);
        CollectionAssert.AreEqual(new PublishStep[] { new(Texts.ImageUploading(1, 2), 0), new(Texts.ImageUploading(2, 2), 0.5), new(Texts.Publishing(false), CanCancel: false) }, steps.All);
    }

    [TestMethod]
    public async Task CancelledUploadPublishesNothing()
    {
        var writer = new FakeWriter();
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new PostActions(writer).PublishLongAsync([("", "Bild")], "de", null, new("Ich", "ich.test", null), "did:plc:me",
            [new([1], "image/jpeg", 1, 1, "")], ct: cancel.Token));
        Assert.IsEmpty(writer.Created);
    }

    private sealed class VideoServer : HttpMessageHandler
    {
        public long Received { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var call = request.RequestUri!.AbsolutePath;
            if (request.Content is { } content)
            {
                Received = (await content.ReadAsByteArrayAsync(ct)).LongLength;
                Assert.AreEqual(Received, content.Headers.ContentLength);
            }
            return new()
            {
                Content = new StringContent(call.EndsWith("getUploadLimits") ? """{"canUpload":true}"""
                    : call.EndsWith("uploadVideo") ? """{"jobId":"1","state":"JOB_STATE_CREATED"}"""
                    : """{"jobStatus":{"jobId":"1","state":"JOB_STATE_COMPLETED","blob":{"$type":"blob"}}}"""),
            };
        }
    }

    [TestMethod]
    public async Task VideoUploadReportsProgress()
    {
        var server = new VideoServer();
        var http = new HttpClient(server);
        var steps = new Steps();
        await VideoService.UploadAsync(http, (_, _) => Task.FromResult("t"), "did:plc:me", "pds.test", () => new MemoryStream(new byte[256 * 1024]), "video/mp4", steps, uploader: http);
        Assert.AreEqual(256 * 1024, server.Received);
        CollectionAssert.AreEqual(new PublishStep[] { new(Texts.VideoUploading(25), 0.25), new(Texts.VideoUploading(50), 0.5), new(Texts.VideoUploading(75), 0.75), new(Texts.VideoProcessing(0)) }, steps.All);
    }

    [TestMethod]
    public void ThreadIsParsed()
    {
        const string post = """{"uri":"at://did:plc:abc/app.bsky.feed.post/X","cid":"c","author":{"did":"did:plc:abc","handle":"ola.test"},"record":{"text":"X"}}""";
        var thread = FeedParser.ParseThread(JsonDocument.Parse($$"""
            {"thread":{"post":{{post.Replace("X", "3")}},"parent":{"post":{{post.Replace("X", "2")}},"parent":{"post":{{post.Replace("X", "1")}} } },
            "replies":[{"post":{{post.Replace("X", "4")}},"replies":[{"post":{{post.Replace("X", "5").Replace("ola", "ewa").Replace("abc", "ewa")}}}]},{"notFound":true,"uri":"at://x"}]} }
            """).RootElement);
        Assert.AreEqual("1,2", string.Join(',', thread.Parents.Select(p => p.Text[0].Text)));
        Assert.AreEqual("3", thread.Post.Text[0].Text);
        Assert.AreEqual("4", thread.Replies.Single().Post.Text[0].Text);
        Assert.AreEqual("5", thread.Replies[0].Replies.Single().Post.Text[0].Text);
        var linear = thread.Linear(_ => true);
        Assert.AreEqual(("4", null, "5", "ola.test"), (linear[0].Text[0].Text, linear[0].ReplyTo?.Name, linear[1].Text[0].Text, linear[1].ReplyTo?.Name));
        Assert.AreEqual(0, thread.Linear(p => p.Text[0].Text != "4").Count);
        Assert.ThrowsExactly<EUforiaException>(() => FeedParser.ParseThread(JsonDocument.Parse("""{"thread":{"notFound":true}}""").RootElement));
    }

    [TestMethod]
    public async Task MuteHidesLoadedPostsOfAccount()
    {
        var actions = new PostActions(new FakeWriter());
        var other = Post with { AtUri = "at://did:plc:xyz/app.bsky.feed.post/1", AuthorDid = "did:plc:xyz" };
        var (state, otherState) = (actions.StateOf(Post), actions.StateOf(other));
        await actions.MuteAsync(Post, true);
        Assert.IsTrue(state.IsHidden && actions.IsMuted(Post) && !otherState.IsHidden && !actions.IsMuted(other));
        await actions.MuteAsync(Post, false);
        Assert.IsFalse(state.IsHidden || actions.IsMuted(Post));
    }

    [TestMethod]
    public async Task HiddenPostsStayHidden()
    {
        var settings = new AppSettings { ShowPostsWithoutLanguage = true }.Hide(Post.AtUri, true);
        var timeline = new FilteredTimeline((_, _) => Task.FromResult(new TimelinePage([Post], null)), settings);
        Assert.IsEmpty(await timeline.NextAsync());
        Assert.AreEqual(0, timeline.Hidden);
        Assert.IsEmpty(settings.Hide(Post.AtUri, false).HiddenPosts);
    }

    [TestMethod]
    public void EditingKeepsTagsAndMentions()
    {
        var post = Post with
        {
            Text = [new("Hallo "), new("@ola.test", new("https://bsky.app/profile/did:plc:a"), "did:plc:a"), new(" "),
                new("#Test", new("https://bsky.app/hashtag/Test"), null, "Test"), new(" "), new("x.test/lang...", new("https://x.test/langer-link"))],
        };
        Assert.AreEqual("Hallo @ola.test #Test https://x.test/langer-link", post.EditableText);
    }

    [TestMethod]
    public async Task FoundPostsAreReportedPageByPage()
    {
        var timeline = new FilteredTimeline((cursor, _) => Task.FromResult(new TimelinePage(
            [Post with { AtUri = "at://" + (cursor ?? "1") }], cursor is null ? "2" : null)), null);
        var pages = new List<int>();
        await timeline.NextAsync(default, found => pages.Add(found.Count));
        CollectionAssert.AreEqual(new[] { 1, 1 }, pages);
    }

    [TestMethod]
    public async Task PinnedPostIgnoresLanguageFilter()
    {
        var timeline = new FilteredTimeline((_, _) => Task.FromResult(new TimelinePage([Post with { IsPinned = true, Languages = ["en"] }], null)), new AppSettings());
        Assert.HasCount(1, await timeline.NextAsync());
    }

    private sealed class FakeWriter : IRecordWriter
    {
        public bool Fail { get; init; }
        public string? Record { get; private set; }
        public string? Deleted { get; private set; }
        public List<(string Collection, string Record, string? Rkey)> Created { get; } = [];
        public string? FailOn { get; init; }
        public Task<PostRef> CreateAsync(string collection, System.Text.Json.Nodes.JsonObject record, string? rkey = null)
        {
            if (Fail || collection == FailOn) throw new HttpRequestException();
            Record ??= record.ToJsonString();
            Created.Add((collection, record.ToJsonString(), rkey));
            return Task.FromResult(new PostRef($"at://did:plc:me/{collection}/{rkey ?? "1"}", "c2"));
        }
        public Task DeleteAsync(string uri) { Deleted = uri; Deletions++; return Task.CompletedTask; }
        public int Deletions { get; private set; }
        public Task PinAsync(PostRef? post) => Task.CompletedTask;
        public Task MuteAsync(string did, bool mute) => Task.CompletedTask;
        public List<string> Uploads { get; } = [];
        public Task<System.Text.Json.Nodes.JsonObject> UploadVideoAsync(Func<Stream> open, string mimeType, IProgress<PublishStep>? progress, CancellationToken ct = default)
        {
            Uploads.Add(mimeType);
            return Task.FromResult(new System.Text.Json.Nodes.JsonObject { ["$type"] = "blob", ["mimeType"] = "video/mp4" });
        }
        public Task<System.Text.Json.Nodes.JsonObject> UploadBlobAsync(byte[] data, string mimeType, CancellationToken ct = default)
        {
            Uploads.Add(mimeType);
            return Task.FromResult(new System.Text.Json.Nodes.JsonObject { ["$type"] = "blob", ["size"] = data.Length });
        }
    }
}

[TestClass]
public class SignInTests
{
    private const string Did = "did:plc:abcdefghijklmnopqrstuvwx";

    [TestMethod]
    public async Task SignInReadsTimelineAndRefreshes()
    {
        var server = new FakeServer();
        var store = new MemoryStore();
        var account = new Account(new HttpClient(server), store);
        var listener = new FakeListener();

        await account.SignInAsync("@Ola.eurosky.social", listener, uri => listener.Approve(server, uri));
        Assert.AreEqual(Did, store.Session!.Did);
        Assert.AreEqual("refresh-1", store.Session.RefreshToken);

        Assert.AreEqual("Hallo", (await account.GetTimelineAsync(null)).Posts.Single().Text.Single().Text);

        server.AcceptedToken = "access-2"; // altes Token abgelaufen
        await account.GetTimelineAsync(null);
        Assert.AreEqual("refresh-2", store.Session!.RefreshToken);

        await account.SignOutAsync();
        Assert.IsNull(store.Session);
        Assert.IsTrue(server.Revoked);
    }

    [TestMethod]
    public async Task PinKeepsRestOfProfile()
    {
        var server = new FakeServer();
        var account = new Account(new HttpClient(server), new MemoryStore());
        var listener = new FakeListener();
        await account.SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));

        await account.PinAsync(new("at://p", "cp"));
        var body = JsonDocument.Parse(server.Written!).RootElement;
        Assert.AreEqual("c-old", body.GetProperty("swapRecord").GetString());
        Assert.AreEqual(Did, body.GetProperty("repo").GetString());
        Assert.AreEqual("""{"displayName":"Ola","avatar":{"$type":"blob","ref":{"$link":"b"}},"neu":[1],"pinnedPost":{"uri":"at://p","cid":"cp"}}""",
            body.GetProperty("record").GetRawText());

        await account.DeleteAsync($"at://{Did}/app.bsky.feed.like/3abc");
        Assert.AreEqual($$"""{"collection":"app.bsky.feed.like","rkey":"3abc","repo":"{{Did}}"}""", server.Written);
    }

    [TestMethod]
    public async Task OutdatedConsentAsksForNewSignIn()
    {
        var server = new FakeServer();
        var store = new MemoryStore();
        var listener = new FakeListener();
        await new Account(new HttpClient(server), store).SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));
        Assert.IsNotNull(new Account(new HttpClient(server), store).Session);

        store.Save(store.Session! with { Scope = null });
        var account = new Account(new HttpClient(server), store);
        Assert.IsNull(account.Session);
        Assert.AreEqual("ola.eurosky.social", account.PreviousHandle);
    }

    [TestMethod]
    public async Task OlderSignInSurvivesRefreshWithItsOldRights()
    {
        var old = OAuthClient.Scope.Replace(" rpc:app.bsky.feed.sendInteractions?aud=*", "");
        Assert.AreNotEqual(OAuthClient.Scope, old);
        var server = new FakeServer();
        var store = new MemoryStore();
        var listener = new FakeListener();
        await new Account(new HttpClient(server), store).SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));
        store.Save(store.Session! with { Scope = old });

        var account = new Account(new HttpClient(server), store);
        Assert.IsFalse(account.CanRateFeeds);
        server.Granted = old;
        server.AcceptedToken = "access-2";
        await account.GetTimelineAsync(null);
        Assert.AreEqual("refresh-2", store.Session!.RefreshToken);
    }

    [TestMethod]
    public async Task ExpiredRefreshTokenSignsOut()
    {
        var server = new FakeServer();
        var store = new MemoryStore();
        var account = new Account(new HttpClient(server), store);
        var listener = new FakeListener();
        await account.SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));

        server.AcceptedToken = "none";
        server.RejectRefresh = true;
        await Assert.ThrowsExactlyAsync<SessionExpiredException>(() => account.GetTimelineAsync(null));
        Assert.IsNull(account.Session);
        Assert.IsNull(store.Session);
    }

    [TestMethod]
    [DataRow("state", "falsch")]
    [DataRow("iss", "https://evil.example")]
    public async Task ForeignCallbackIsRejected(string field, string value)
    {
        var server = new FakeServer();
        var store = new MemoryStore();
        var listener = new FakeListener();
        var account = new Account(new HttpClient(server), store);
        await Assert.ThrowsExactlyAsync<EUforiaException>(() => account.SignInAsync("ola.eurosky.social", listener, async uri =>
        {
            await listener.Approve(server, uri);
            listener.Answer[field] = value;
        }));
        Assert.IsNull(store.Session);
    }

    [TestMethod]
    public async Task FeedIsAskedAgainAfterAShortFailure()
    {
        var server = new FakeServer();
        var listener = new FakeListener();
        var account = new Account(new HttpClient(server), new MemoryStore()) { FeedRetryDelay = TimeSpan.FromMilliseconds(1) };
        await account.SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));

        server.FeedFailures = 2;
        Assert.HasCount(1, (await account.GetFeedAsync("at://f", [], null)).Posts);

        server.FeedFailures = 3;
        var error = await Assert.ThrowsExactlyAsync<EUforiaException>(() => account.GetFeedAsync("at://f", [], null));
        Assert.AreEqual(Texts.FeedUnavailable("InvalidRequest"), error.Message);
        Assert.AreEqual(0, server.FeedFailures);
    }

    [TestMethod]
    public async Task ReadsRunTogetherAndRefreshOnlyOnce()
    {
        var server = new FakeServer();
        var listener = new FakeListener();
        var account = new Account(new HttpClient(server), new MemoryStore());
        await account.SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri));
        await account.GetTimelineAsync(null);

        // Beide Abfragen sind unterwegs, bevor eine beantwortet ist, und beide brauchen ein neues Token.
        server.AcceptedToken = "access-2";
        server.BothArrived = new();
        var pages = await Task.WhenAll(account.GetTimelineAsync(null), account.GetTimelineAsync(null)).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.IsTrue(pages.All(p => p.Posts.Count == 1));
        Assert.AreEqual(1, server.Refreshes);
        Assert.AreEqual("access-2", account.Session!.AccessToken);
    }

    [TestMethod]
    [DoNotParallelize]
    public void AgeIsReadable()
    {
        var now = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        try
        {
            Texts.Use("de");
            string Age(double days, bool dates = false) => Texts.Age(now.AddDays(-days), now, dates);
            Assert.AreEqual("5 Std.", Age(5.1 / 24));
            Assert.AreEqual("1 Tag", Age(1.5));
            Assert.AreEqual("29 Tage", Age(29.9));
            Assert.AreEqual("1 Monat", Age(30));
            Assert.AreEqual("2 Monate", Age(62));
            Assert.AreEqual("11 Monate", Age(364));
            Assert.AreEqual("1 Jahr", Age(365));
            Assert.AreEqual("2 Jahre", Age(740));
            Assert.AreEqual("20.12.2026", Age(3, dates: true));
            Texts.Use("pl");
            Assert.AreEqual("1 dzień", Age(1));
            Assert.AreEqual("3 lata", Age(3.1 * 366));
            Assert.AreEqual("5 lat", Age(5.1 * 366));
            Assert.AreEqual("12 lat", Age(12.1 * 366));
        }
        finally { Texts.Use("pl"); }
    }

    [TestMethod]
    public async Task OtherAccountIsRejected()
    {
        var server = new FakeServer { TokenSubject = "did:plc:zzzzzzzzzzzzzzzzzzzzzzzz" };
        var listener = new FakeListener();
        var account = new Account(new HttpClient(server), new MemoryStore());
        await Assert.ThrowsExactlyAsync<EUforiaException>(() =>
            account.SignInAsync("ola.eurosky.social", listener, uri => listener.Approve(server, uri)));
        Assert.IsNull(account.Session);
    }

    [TestMethod]
    [DataRow("ola")]
    [DataRow("ola@example.com")]
    [DataRow("evil.com/path")]
    [DataRow("")]
    public async Task InvalidHandleIsRejectedBeforeAnyRequest(string handle)
    {
        var server = new FakeServer();
        await Assert.ThrowsExactlyAsync<EUforiaException>(() => new IdentityResolver(new HttpClient(server)).ResolveAsync(handle));
        Assert.AreEqual(0, server.Requests);
    }

    private sealed class MemoryStore : ISessionStore
    {
        public Session? Session { get; private set; }
        public Session? Load() => Session;
        public void Save(Session session) => Session = session;
        public void Clear() => Session = null;
    }

    private sealed class FakeListener : ICallbackListener
    {
        public Dictionary<string, string> Answer { get; private set; } = [];
        public Uri RedirectUri { get; } = new("http://127.0.0.1:5000/callback");
        public Task<IReadOnlyDictionary<string, string>> WaitAsync(CancellationToken ct) => Task.FromResult<IReadOnlyDictionary<string, string>>(Answer);
        public Task Approve(FakeServer server, Uri uri)
        {
            Assert.AreEqual("urn:req", HttpUtility.ParseQueryString(uri.Query)["request_uri"]);
            Answer = new() { ["state"] = server.Par!["state"]!, ["iss"] = "https://eurosky.test", ["code"] = "code-1" };
            return Task.CompletedTask;
        }
        public void Dispose() { }
    }

    /// <summary>Verlangt wie ein echter Server DPoP-Nonce, PKCE und passende Tokens.</summary>
    private sealed class FakeServer : HttpMessageHandler
    {
        public int Requests { get; private set; }
        public System.Collections.Specialized.NameValueCollection? Par { get; private set; }
        public string AcceptedToken { get; set; } = "access-1";
        public string TokenSubject { get; init; } = Did;
        public bool RejectRefresh { get; set; }
        /// <summary>Die Rechte, die der Server mit dem Token bestätigt.</summary>
        public string? Granted { get; set; }
        /// <summary>So oft antwortet der Feed noch mit einem Fehler.</summary>
        public int FeedFailures { get; set; }
        public int Refreshes { get; private set; }
        /// <summary>Gesetzt: Die erste Abfrage der Timeline wird erst beantwortet, wenn auch die zweite da ist.</summary>
        public TaskCompletionSource? BothArrived { get; set; }
        private int arrived;
        public bool Revoked { get; private set; }
        public string? Written { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            var uri = request.RequestUri!;
            var isJson = request.Content?.Headers.ContentType?.MediaType == "application/json";
            var form = request.Content is null || isJson ? [] : HttpUtility.ParseQueryString(await request.Content.ReadAsStringAsync(ct));
            if (request.Headers.TryGetValues("DPoP", out var proofs))
            {
                var payload = JsonDocument.Parse(Base64Url.DecodeFromChars(proofs.Single().Split('.')[1])).RootElement;
                Assert.AreEqual(uri.GetLeftPart(UriPartial.Path), payload.GetProperty("htu").GetString());
                Assert.AreEqual(request.Method.Method, payload.GetProperty("htm").GetString());
                if (!payload.TryGetProperty("nonce", out var nonce) || nonce.GetString() != "n1")
                    return Reply(request.Method == HttpMethod.Get ? HttpStatusCode.Unauthorized : HttpStatusCode.BadRequest, """{"error":"use_dpop_nonce"}""");
            }

            switch (uri.AbsolutePath)
            {
                case "/.well-known/atproto-did": return Reply(HttpStatusCode.OK, Did);
                case $"/{Did}":
                    return Reply(HttpStatusCode.OK, $$"""
                        {"id":"{{Did}}","alsoKnownAs":["at://ola.eurosky.social"],
                        "service":[{"id":"#atproto_pds","serviceEndpoint":"https://eurosky.test"}]}
                        """);
                case "/.well-known/oauth-protected-resource":
                    return Reply(HttpStatusCode.OK, """{"authorization_servers":["https://eurosky.test"]}""");
                case "/.well-known/oauth-authorization-server":
                    return Reply(HttpStatusCode.OK, """
                        {"issuer":"https://eurosky.test","pushed_authorization_request_endpoint":"https://eurosky.test/oauth/par",
                        "authorization_endpoint":"https://eurosky.test/oauth/authorize","token_endpoint":"https://eurosky.test/oauth/token",
                        "revocation_endpoint":"https://eurosky.test/oauth/revoke"}
                        """);
                case "/oauth/par":
                    Par = form;
                    return Reply(HttpStatusCode.Created, """{"request_uri":"urn:req"}""");
                case "/oauth/revoke":
                    Revoked = true;
                    return Reply(HttpStatusCode.OK, "");
                case "/oauth/token" when form["grant_type"] == "authorization_code":
                    Assert.AreEqual(Par!["code_challenge"], DpopKey.Sha256(form["code_verifier"]!));
                    return Token(1);
                case "/oauth/token":
                    Refreshes++;
                    return RejectRefresh || form["refresh_token"] != "refresh-1"
                        ? Reply(HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""") : Token(2);
                case "/xrpc/com.atproto.repo.getRecord":
                    return Reply(HttpStatusCode.OK, """{"uri":"at://x","cid":"c-old","value":{"displayName":"Ola","avatar":{"$type":"blob","ref":{"$link":"b"}},"neu":[1]}}""");
                case "/xrpc/com.atproto.repo.putRecord" or "/xrpc/com.atproto.repo.deleteRecord":
                    Written = await request.Content!.ReadAsStringAsync(ct);
                    return Reply(HttpStatusCode.OK, "{}");
                case "/xrpc/app.bsky.feed.getFeed" when FeedFailures > 0:
                    FeedFailures--;
                    return Reply(HttpStatusCode.BadRequest, """{"error":"InvalidRequest","message":"could not resolve"}""");
                case "/xrpc/app.bsky.feed.getFeed" or "/xrpc/app.bsky.feed.getTimeline":
                    if (BothArrived is { } both)
                    {
                        if (Interlocked.Increment(ref arrived) == 2) both.SetResult();
                        await both.Task;
                    }
                    return request.Headers.GetValues("Authorization").Single() == $"DPoP {AcceptedToken}"
                        ? Reply(HttpStatusCode.OK, $$$"""
                            {"feed":[{"post":{"uri":"at://{{{Did}}}/app.bsky.feed.post/1","author":{"did":"{{{Did}}}","handle":"ola.eurosky.social"},"record":{"text":"Hallo"} } }]}
                            """)
                        : Reply(HttpStatusCode.Unauthorized, """{"error":"invalid_token"}""");
                default: return Reply(HttpStatusCode.NotFound, "");
            }
        }

        private HttpResponseMessage Token(int n) => Reply(HttpStatusCode.OK,
            $$"""{"access_token":"access-{{n}}","refresh_token":"refresh-{{n}}","sub":"{{TokenSubject}}",{{(Granted is null ? "" : $"\"scope\":\"{Granted}\",")}}"expires_in":3600}""");

        private static HttpResponseMessage Reply(HttpStatusCode status, string body)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) };
            response.Headers.Add("DPoP-Nonce", "n1");
            return response;
        }
    }
}
