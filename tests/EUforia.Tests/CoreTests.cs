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
            { Banner = new("https://cdn.test/b"), Description = "Hej", Pronouns = "ona/jej", Links = profile.Links, Followers = 36294927, Posts = 3 }, profile);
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
    [DataRow("""["en"]""", false)]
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
            var posts = Enumerable.Range(0, 20).Select(i => german with { AtUri = $"{calls}/{i}", Languages = [i < 8 ? "de" : "en"] });
            return Task.FromResult(new TimelinePage([.. posts], $"c{calls}"));
        }, new AppSettings());

        Assert.HasCount(24, await timeline.NextAsync());
        Assert.AreEqual(3, calls);
        Assert.AreEqual(36, timeline.Hidden);
        Assert.IsFalse(timeline.AtEnd);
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
        public bool Revoked { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests++;
            var uri = request.RequestUri!;
            var form = request.Content is null ? [] : HttpUtility.ParseQueryString(await request.Content.ReadAsStringAsync(ct));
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
                    return RejectRefresh || form["refresh_token"] != "refresh-1"
                        ? Reply(HttpStatusCode.BadRequest, """{"error":"invalid_grant"}""") : Token(2);
                case "/xrpc/app.bsky.feed.getTimeline":
                    return request.Headers.GetValues("Authorization").Single() == $"DPoP {AcceptedToken}"
                        ? Reply(HttpStatusCode.OK, $$$"""
                            {"feed":[{"post":{"uri":"at://{{{Did}}}/app.bsky.feed.post/1","author":{"did":"{{{Did}}}","handle":"ola.eurosky.social"},"record":{"text":"Hallo"} } }]}
                            """)
                        : Reply(HttpStatusCode.Unauthorized, """{"error":"invalid_token"}""");
                default: return Reply(HttpStatusCode.NotFound, "");
            }
        }

        private HttpResponseMessage Token(int n) => Reply(HttpStatusCode.OK,
            $$"""{"access_token":"access-{{n}}","refresh_token":"refresh-{{n}}","sub":"{{TokenSubject}}","expires_in":3600}""");

        private static HttpResponseMessage Reply(HttpStatusCode status, string body)
        {
            var response = new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8) };
            response.Headers.Add("DPoP-Nonce", "n1");
            return response;
        }
    }
}
