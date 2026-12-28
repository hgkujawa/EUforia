using EUforia.Core;

namespace EUforia;

/// <summary>Woher die Seiten ihre Beiträge holen: vom angemeldeten Konto oder im Demo-Modus aus öffentlichen Daten.</summary>
public static class Source
{
    // Was in dieser Sitzung gespeichert oder entfernt wurde, bis die Beiträge neu geladen sind.
    private static readonly Dictionary<string, bool> savedNow = [];

    public static bool IsSaved(Post post) => savedNow.TryGetValue(post.AtUri, out var saved) ? saved : post.Bookmarked;

    public static async Task SaveAsync(Post post, bool save)
    {
#if DEBUG
        if (Demo)
        {
            demoSaved.RemoveAll(p => p.AtUri == post.AtUri);
            if (save) demoSaved.Insert(0, post with { Bookmarked = true });
        }
        else
#endif
        await App.Account.BookmarkAsync(post.AtUri, post.Cid, save);
        savedNow[post.AtUri] = save;
    }

    public static async Task<TimelinePage> FeedAsync(string uri, string? cursor, CancellationToken ct)
    {
        _ = Handles.LearnFeedAsync(uri);
        // "For You" liefert ohne Anmeldung nur einen Hinweis, deshalb im Test die Beiträge der Startseite.
        var page = QuickChecks ? await TimelineAsync(cursor, ct) : await LoadFeedAsync(uri, cursor, ct);
        return page with { Posts = [.. page.Posts.Select(p => p with { FeedUri = uri })] };
    }

    /// <summary>"--new-posts" im Demo-Modus: in den ersten Sekunden fehlen die neuesten Beiträge, und die App sieht alle paar Sekunden nach.</summary>
    public static bool QuickChecks => Demo && Environment.GetCommandLineArgs().Contains("--new-posts");

    public static async Task<TimelinePage> TimelineAsync(string? cursor, CancellationToken ct) => HideNewest(await LoadTimelineAsync(cursor, ct));

    private static TimelinePage HideNewest(TimelinePage page)
    {
        if (!QuickChecks || DateTime.Now - System.Diagnostics.Process.GetCurrentProcess().StartTime > TimeSpan.FromSeconds(7)) return page;
        return page with { Posts = [.. page.Posts.Except(page.Posts.Where(App.Store.Settings.Accepts).Take(2))] };
    }

    /// <summary>
    /// Ein Feed, den man gezielt öffnet. Seine Beiträge sind oft englisch, und man will sie sehen,
    /// also gilt der Sprachfilter nicht, wohl aber alles Stummgeschaltete.
    /// </summary>
    public static async Task<TimelinePage> OpenedFeedAsync(string uri, string? cursor, CancellationToken ct)
    {
        var page = await FeedAsync(uri, cursor, ct);
        var settings = App.Store.Settings;
        return page with { Posts = [.. page.Posts.Where(p => !p.AuthorIsMuted && !settings.Mutes(p) && !settings.HiddenPosts.Contains(p.AtUri))] };
    }

    /// <summary>Ob "Mehr davon" und "Weniger davon" gehen, ohne sich vorher neu anzumelden.</summary>
    public static bool CanRateFeeds => Demo || App.Account.CanRateFeeds;

    public static Task RateAsync(Post post, bool more, string service) => Demo ? Task.CompletedTask : App.Account.RateAsync(post, more, service);

    /// <summary>Die Konten einer Liste; angemeldet auch mit der Angabe, wem man schon folgt.</summary>
    public static Task<PeoplePage> ListPeopleAsync(string list, string? cursor, CancellationToken ct) =>
        Demo || App.Account.Session is null ? Handles.ListPeopleAsync(list, cursor, ct) : App.Account.GetListPeopleAsync(list, cursor, ct);

    /// <summary>Falsch, wenn die Anmeldung noch aus einer Version ohne diese Listen stammt; dann fehlen manche Konten.</summary>
    public static bool CanListPeople => Demo || App.Account.CanListPeople;

    public static async Task<PeoplePage> PeopleAsync(string did, bool follows, string? cursor, CancellationToken ct) =>
        !Demo && App.Account.CanListPeople ? await App.Account.GetPeopleAsync(did, follows, cursor, ct) : await Handles.PeopleAsync(did, follows, cursor, ct);

    /// <summary>
    /// Gefundene Personen. Die Vorschläge kommen dazu, weil die Suche sonst Konten auslässt, die sich Abgemeldeten nicht zeigen,
    /// und Handles findet, die so beginnen.
    /// </summary>
    public static async Task<PeoplePage> FindPeopleAsync(string query, string? cursor, CancellationToken ct)
    {
        var search = !Demo && App.Account.CanListPeople ? App.Account.SearchPeopleAsync(query, cursor, ct) : Handles.SearchAsync(query, cursor, ct);
        if (cursor is not null) return await search;
        IReadOnlyList<Profile> suggested = [];
        try { suggested = await Handles.SuggestAsync(query, ct); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException) { }
        var page = await search;
        return page with { People = PeoplePage.Merge(suggested, page.People) };
    }

    public static async Task<Post> EditPostAsync(Post post, string text)
    {
#if DEBUG
        // Im Demo-Modus nur so tun, als hätte der Server die Änderung übernommen.
        if (Demo)
        {
            await Task.Delay(500);
            return post with { Text = [new(text.Replace('\r', '\n').Trim())], EditedAt = DateTimeOffset.UtcNow };
        }
#endif
        return await App.Account.EditPostAsync(post, text, ResolveHandleAsync);
    }

    public static async Task<TimelinePage> SavedAsync(string? cursor, CancellationToken ct)
    {
#if DEBUG
        if (Demo) return new([.. demoSaved], null);
#endif
        var page = await App.Account.GetBookmarksAsync(cursor, ct);
        // Frisch geladen gilt wieder, was der Server sagt.
        if (cursor is null) savedNow.Clear();
        return page;
    }

#if DEBUG
    private static readonly List<Post> demoSaved = [];
#endif

#if DEBUG
    // "EUforia.exe --demo" zeigt öffentliche Beiträge, um die Oberfläche ohne Konto zu prüfen.
    // Das Testpaket "EUforia.Test" läuft immer so, denn beim Start über das Startmenü gibt es keine Argumente.
    public static readonly bool Demo = Environment.GetCommandLineArgs().Contains("--demo") || Environment.ProcessPath?.Contains(@"\EUforia.Test_") == true;

    // "--showcase <Ordner>" zeigt statt öffentlicher Beiträge erfundene aus diesem Ordner, für Store-Screenshots
    // ohne Inhalte echter Personen. Die Dateien heißen wie der Aufruf, etwa app.bsky.feed.getFeed.json, wahlweise
    // mit Sprache (app.bsky.feed.getFeed.de.json). Bilder liefert ein kleiner Webserver auf 127.0.0.1 aus dem Ordner.
    private static readonly string? showcase = Environment.GetCommandLineArgs() is var showArgs
        && Array.IndexOf(showArgs, "--showcase") is var showAt and >= 0 && showAt + 1 < showArgs.Length ? showArgs[showAt + 1] : null;

    private static string? showcaseBase;

    public static Session DemoSession => new()
    {
        Did = "did:plc:ooensn4mr5mhznzypvxelfa3", Handle = showcase is null ? "demo.eurosky.social" : "anna.rentenbaer.de", Scope = OAuthClient.Scope, Pds = new("https://eurosky.invalid"),
        TokenEndpoint = new("https://eurosky.invalid"), DpopKey = new DpopKey().Export(), AccessToken = "", RefreshToken = "",
        ExpiresAt = DateTimeOffset.MaxValue,
    };

    public static string? CurrentDid => App.Account.Session?.Did;

    // Im Demo-Modus zwei Konten, um den Kontowechsel zu prüfen.
    public static SessionList DemoSessions => new SessionList()
        .With(DemoSession with { Did = "did:plc:demosecond", Handle = showcase is null ? "zweites.eurosky.social" : "tomek.rentenbaer.de" })
        .With(DemoSession);

    private static async Task<TimelinePage> LoadTimelineAsync(string? cursor, CancellationToken ct)
    {
        // "--slow" lässt die Startseite fünf Sekunden laden, um die Platzhalter zu prüfen.
        if (Demo && Environment.GetCommandLineArgs().Contains("--slow")) await Task.Delay(5000, ct);
        return await (Demo
            ? DemoAsync("app.bsky.feed.getFeed?feed=at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.generator/whats-hot", cursor, ct)
            : App.Account.GetTimelineAsync(cursor, ct));
    }

    private static Task<TimelinePage> LoadFeedAsync(string uri, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.getFeed?feed={Uri.EscapeDataString(uri)}", cursor, ct)
        : App.Account.GetFeedAsync(uri, App.Store.Settings.Languages, cursor, ct);

    public static async Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct)
    {
        if (!Demo) return await App.Account.FindFeedsAsync(query, ct);
        using var json = await DemoJsonAsync($"app.bsky.unspecced.getPopularFeedGenerators?limit=30&query={Uri.EscapeDataString(query)}", ct);
        return FeedParser.ParseFeeds(json.RootElement);
    }

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => Demo
        ? DemoAsync($"app.bsky.feed.searchPosts?q={Uri.EscapeDataString(query)}", cursor, ct)
        : App.Account.SearchAsync(query, cursor, ct);

    public static async Task<TimelinePage> AuthorPostsAsync(string did, string? cursor, CancellationToken ct)
    {
        if (Demo && Environment.GetCommandLineArgs().Contains("--slow")) await Task.Delay(5000, ct);
        return await (Demo ? DemoAsync($"app.bsky.feed.getAuthorFeed?filter=posts_and_author_threads&includePins=true&actor={did}", cursor, ct) : App.Account.GetAuthorPostsAsync(did, cursor, ct));
    }

    public static async Task<TimelinePage> ProfilePostsAsync(string did, ProfileTab tab, string? cursor, CancellationToken ct)
    {
        if (tab == ProfileTab.Posts) return await AuthorPostsAsync(did, cursor, ct);
        if (!Demo) return await App.Account.GetProfilePostsAsync(did, tab, cursor, ct);
        if (tab != ProfileTab.Likes)
        {
            var page = await DemoAsync($"app.bsky.feed.getAuthorFeed?filter={tab.Filter()}&actor={did}", cursor, ct);
            return tab == ProfileTab.Replies ? page.OnlyReplies() : page;
        }
        // Die öffentliche Schnittstelle kennt keine "Gefällt mir"-Listen, im Demo-Modus stehen dort Beispiele.
        using var likes = System.Text.Json.JsonDocument.Parse("""
            {"records":[{"value":{"subject":{"uri":"at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.post/3mnslrkd6ok2g"}}},
            {"value":{"subject":{"uri":"at://did:plc:z72i7hdynmk6r22z27h6tvur/app.bsky.feed.post/3lv2nr32whs2m"}}}]}
            """);
        var (uris, next) = FeedParser.ParseLikes(likes.RootElement);
        using var json = await DemoJsonAsync("app.bsky.feed.getPosts?" + string.Join("&", uris.Select(u => $"uris={Uri.EscapeDataString(u)}")), ct);
        return FeedParser.InOrder(FeedParser.Parse(json.RootElement).Posts, uris, next);
    }

    public static async Task<Profile> ProfileAsync(string did, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetProfileAsync(did, ct);
        if (did == DemoSession.Did && demoProfile is { } edited) return edited;
        using var json = await DemoJsonAsync($"app.bsky.actor.getProfile?actor={did}", ct);
        return FeedParser.ParseProfile(json.RootElement);
    }

    public static Task<Profile> OwnProfileAsync() => Demo ? ProfileAsync(DemoSession.Did, default) : App.Account.GetOwnProfileAsync();

    // Im Demo-Modus bleiben Änderungen am eigenen Profil im Speicher.
    private static Profile? demoProfile;

    public static async Task<IReadOnlyList<LinkEdit>> OwnLinksAsync()
    {
        if (!Demo) return await App.Account.GetOwnLinksAsync();
        var profile = await ProfileAsync(DemoSession.Did, default);
        return [.. profile.Links.Select(l => new LinkEdit(l.Uri.AbsoluteUri, l.Title))];
    }

    public static async Task UpdateProfileAsync(ProfileEdit edit)
    {
        if (!Demo) { await App.Account.UpdateProfileAsync(edit); return; }
        var profile = await ProfileAsync(DemoSession.Did, default);
        Uri? Picture(ImageChange? change, Uri? old, string name)
        {
            if (change is ImageChange.Remove) return null;
            if (change is not ImageChange.Replace { Data: var data }) return old;
            var path = Path.Combine(Path.GetTempPath(), $"euforia-demo-{name}-{Guid.NewGuid():N}.jpg");
            File.WriteAllBytes(path, data);
            return new Uri(path);
        }
        demoProfile = profile with
        {
            Name = edit.Name.Trim().Length > 0 ? edit.Name.Trim() : profile.Handle, Description = edit.Description.Trim(), Pronouns = edit.Pronouns.Trim(),
            Avatar = Picture(edit.Avatar, profile.Avatar, "avatar"), Banner = Picture(edit.Banner, profile.Banner, "banner"),
            Links = edit.Links is null ? profile.Links : [.. edit.Links.Select(l => ProfileLinks.Normalize(l.Url) is { } url
                ? new ProfileLink(new Uri(url), l.Title.Trim().Length > 0 ? l.Title.Trim() : new Uri(url).Host, null) : null).OfType<ProfileLink>()],
        };
    }

    public static async Task<NotificationPage> NotificationsAsync(string? cursor, bool mentionsOnly, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetNotificationsAsync(cursor, mentionsOnly, ct);
        if (cursor is not null) return new([], null);
        // Im Demo-Modus aus öffentlichen Beiträgen nachgestellt.
        var posts = (await TimelineAsync(null, ct)).Posts.Where(p => p.RepostedBy is null).ToList();
        Actor A(int i) => new(posts[i].AuthorDid, posts[i].AuthorName, posts[i].AuthorHandle, posts[i].Avatar);
        var now = DateTimeOffset.Now;
        List<Notification> all =
        [
            new() { Reason = "reply", Authors = [A(0)], PostUri = posts[0].AtUri, At = now.AddMinutes(-3) },
            new() { Reason = "like", Authors = [.. Enumerable.Range(1, Math.Min(14, posts.Count - 1)).Select(A).DistinctBy(a => a.Did)], SubjectUri = posts[5].AtUri, At = now.AddMinutes(-20) },
            new() { Reason = "follow", Authors = [A(6), A(7)], At = now.AddHours(-1) },
            new() { Reason = "mention", Authors = [A(8)], PostUri = posts[8].AtUri, At = now.AddHours(-2), IsRead = true },
            new() { Reason = "repost", Authors = [A(9)], SubjectUri = posts[5].AtUri, At = now.AddHours(-3), IsRead = true },
            new() { Reason = "subscribed-post", Authors = [A(10)], PostUri = posts[10].AtUri, At = now.AddHours(-5), IsRead = true },
        ];
        return new([.. all.Where(n => !mentionsOnly || n.Reason is "reply" or "mention" or "quote")], null);
    }

    public static async Task<List<Post>> PostsAsync(IEnumerable<string> uris, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetPostsAsync(uris, ct);
        var posts = new List<Post>();
        foreach (var chunk in uris.Chunk(25))
        {
            using var json = await DemoJsonAsync("app.bsky.feed.getPosts?" + string.Join("&", chunk.Select(u => $"uris={Uri.EscapeDataString(u)}")), ct);
            posts.AddRange(NotificationParser.ParsePosts(json.RootElement));
        }
        return posts;
    }

    public static Task<int> UnreadCountAsync(CancellationToken ct) => Demo ? Task.FromResult(3) : App.Account.GetUnreadCountAsync(ct);

    public static Task UpdateSeenAsync() => Demo ? Task.CompletedTask : App.Account.UpdateSeenAsync(DateTimeOffset.UtcNow);

    public static Task SubscribeAsync(string did, ActivitySubscription subscription) =>
        Demo ? Task.CompletedTask : App.Account.SetActivitySubscriptionAsync(did, subscription);

    public static async Task<List<UserList>> OwnListsAsync(CancellationToken ct) => Demo
        ? [new($"at://{DemoSession.Did}/app.bsky.graph.list/1", "Rodzina"), new($"at://{DemoSession.Did}/app.bsky.graph.list/2", "Przyjaciele z Krakowa")]
        : await App.Account.GetOwnListsAsync(ct);

    /// <summary>Stummgeschaltete Wörter vom Konto; die App merkt sie sich für die Filter.</summary>
    public static async Task<List<MutedWord>> LoadMutedWordsAsync(CancellationToken ct)
    {
        if (Demo) return App.Store.Settings.MutedWords;
        using var prefs = await App.Account.GetPreferencesAsync(ct);
        var words = MutedWords.Parse(prefs.RootElement);
        App.Store.SaveSettings(App.Store.Settings with { MutedWords = words, Content = ContentFilters.Parse(prefs.RootElement) });
        return words;
    }

    public static async Task SaveContentFiltersAsync(ContentFilters filters)
    {
        if (!Demo)
            using (var prefs = await App.Account.GetPreferencesAsync())
                await App.Account.PutPreferencesAsync(filters.Apply(prefs.RootElement));
        App.Store.SaveSettings(App.Store.Settings with { Content = filters });
    }

    /// <summary>Liest die Einstellungen frisch, damit Änderungen anderer Apps erhalten bleiben, und ersetzt nur die Wörter.</summary>
    public static async Task SaveMutedWordsAsync(List<MutedWord> words)
    {
        if (!Demo)
        {
            using var prefs = await App.Account.GetPreferencesAsync();
            await App.Account.PutPreferencesAsync(MutedWords.WithWords(prefs.RootElement, words));
        }
        App.Store.SaveSettings(App.Store.Settings with { MutedWords = words });
    }

    public static async Task<(List<Profile> Profiles, string? Cursor)> ModeratedAccountsAsync(bool blocked, string? cursor, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetModeratedAccountsAsync(blocked, cursor, ct);
        // Im Demo-Modus: ein paar Leute aus der Timeline.
        var posts = (await TimelineAsync(null, ct)).Posts.DistinctBy(p => p.AuthorDid).Skip(blocked ? 3 : 0).Take(3);
        return ([.. posts.Select(p => new Profile(p.AuthorName, p.AuthorHandle, p.Avatar)
        {
            Did = p.AuthorDid, IsMuted = !blocked, BlockUri = blocked ? $"at://{DemoSession.Did}/app.bsky.graph.block/{p.AuthorDid.GetHashCode():x}" : null,
        })], null);
    }

    public static async Task<PostThread> ThreadAsync(string uri, CancellationToken ct)
    {
        if (!Demo) return await App.Account.GetThreadAsync(uri, ct);
        using var json = await DemoJsonAsync($"app.bsky.feed.getPostThread?depth=10&parentHeight=20&uri={Uri.EscapeDataString(uri)}", ct);
        return FeedParser.ParseThread(json.RootElement);
    }

    public static IRecordWriter Writer => Demo ? new DemoWriter() : App.Account;

    public static Task<string?> ResolveHandleAsync(string handle) => Handles.ResolveAsync(handle);

    // Im Demo-Modus wird nichts veröffentlicht.
    private sealed class DemoWriter : IRecordWriter
    {
        public Task<PostRef> CreateAsync(string collection, System.Text.Json.Nodes.JsonObject record, string? rkey = null) =>
            Task.FromResult(new PostRef($"at://{DemoSession.Did}/{collection}/{rkey ?? Guid.NewGuid().ToString("N")}", "demo"));
        public Task DeleteAsync(string uri) => Task.CompletedTask;
        public Task PinAsync(PostRef? post) => Task.CompletedTask;
        public Task MuteAsync(string did, bool mute) => Task.CompletedTask;
        public async Task<System.Text.Json.Nodes.JsonObject> UploadVideoAsync(Func<Stream> open, string mimeType, IProgress<PublishStep>? progress, CancellationToken ct = default)
        {
            await using var file = open();
            foreach (var percent in new[] { 20, 60, 90 }) { progress?.Report(new(Texts.VideoUploading(percent), percent / 100.0)); await Task.Delay(800, ct); }
            foreach (var percent in new[] { 0, 50 }) { progress?.Report(new(Texts.VideoProcessing(percent), percent > 0 ? percent / 100.0 : null)); await Task.Delay(800, ct); }
            return new() { ["$type"] = "blob", ["mimeType"] = "video/mp4", ["size"] = file.Length };
        }
        public async Task<System.Text.Json.Nodes.JsonObject> UploadBlobAsync(byte[] data, string mimeType, CancellationToken ct = default)
        {
            await Task.Delay(800, ct);
            return new() { ["$type"] = "blob", ["mimeType"] = mimeType, ["size"] = data.Length };
        }
    }

    private static string ShowcaseBase()
    {
        if (showcaseBase is not null) return showcaseBase;
        var listener = new System.Net.HttpListener();
        var port = 47000 + Random.Shared.Next(1000);
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        _ = Task.Run(async () =>
        {
            while (listener.IsListening)
            {
                var context = await listener.GetContextAsync();
                var path = Path.Combine(showcase!, Path.GetFileName(context.Request.Url!.AbsolutePath));
                if (File.Exists(path))
                {
                    context.Response.ContentType = path.EndsWith(".png") ? "image/png" : "image/jpeg";
                    var bytes = await File.ReadAllBytesAsync(path);
                    await context.Response.OutputStream.WriteAsync(bytes);
                }
                else context.Response.StatusCode = 404;
                context.Response.Close();
            }
        });
        return showcaseBase = $"http://127.0.0.1:{port}";
    }

    private static async Task<TimelinePage> DemoAsync(string call, string? cursor, CancellationToken ct)
    {
        using var json = await DemoJsonAsync($"{call}&limit=50{(cursor is null ? "" : $"&cursor={Uri.EscapeDataString(cursor)}")}", ct);
        return FeedParser.Parse(json.RootElement);
    }

    private static async Task<System.Text.Json.JsonDocument> DemoJsonAsync(string call, CancellationToken ct)
    {
        if (showcase is not null)
        {
            var method = call.Split('?')[0];
            var file = new[] { $"{method}.{Texts.Language}.json", $"{method}.json" }.Select(n => Path.Combine(showcase, n)).FirstOrDefault(File.Exists);
            var text = file is null ? "{}" : await File.ReadAllTextAsync(file, ct);
            return System.Text.Json.JsonDocument.Parse(text.Replace("{base}", ShowcaseBase()));
        }
        using var http = new HttpClient { DefaultRequestHeaders = { { "Accept-Language", "de,pl" }, { "User-Agent", "EUforia/1.5.0" } } };
        return System.Text.Json.JsonDocument.Parse(await http.GetStringAsync($"https://api.bsky.app/xrpc/{call}", ct));
    }
#else
    public const bool Demo = false;

    public static Session? DemoSession => null;

    public static SessionList DemoSessions => new();

    public static string? CurrentDid => App.Account.Session?.Did;

    private static Task<TimelinePage> LoadTimelineAsync(string? cursor, CancellationToken ct) => App.Account.GetTimelineAsync(cursor, ct);

    private static Task<TimelinePage> LoadFeedAsync(string uri, string? cursor, CancellationToken ct) =>
        App.Account.GetFeedAsync(uri, App.Store.Settings.Languages, cursor, ct);

    public static Task<IReadOnlyList<FeedInfo>> FindFeedsAsync(string query, CancellationToken ct) => App.Account.FindFeedsAsync(query, ct);

    public static Task<TimelinePage> SearchAsync(string query, string? cursor, CancellationToken ct) => App.Account.SearchAsync(query, cursor, ct);

    public static Task<TimelinePage> AuthorPostsAsync(string did, string? cursor, CancellationToken ct) => App.Account.GetAuthorPostsAsync(did, cursor, ct);

    public static Task<TimelinePage> ProfilePostsAsync(string did, ProfileTab tab, string? cursor, CancellationToken ct) => App.Account.GetProfilePostsAsync(did, tab, cursor, ct);

    public static Task<Profile> ProfileAsync(string did, CancellationToken ct) => App.Account.GetProfileAsync(did, ct);

    public static Task<Profile> OwnProfileAsync() => App.Account.GetOwnProfileAsync();

    public static Task UpdateProfileAsync(ProfileEdit edit) => App.Account.UpdateProfileAsync(edit);

    public static Task<IReadOnlyList<LinkEdit>> OwnLinksAsync() => App.Account.GetOwnLinksAsync();

    public static Task<List<UserList>> OwnListsAsync(CancellationToken ct) => App.Account.GetOwnListsAsync(ct);

    public static Task<NotificationPage> NotificationsAsync(string? cursor, bool mentionsOnly, CancellationToken ct) =>
        App.Account.GetNotificationsAsync(cursor, mentionsOnly, ct);

    public static Task<List<Post>> PostsAsync(IEnumerable<string> uris, CancellationToken ct) => App.Account.GetPostsAsync(uris, ct);

    public static Task<int> UnreadCountAsync(CancellationToken ct) => App.Account.GetUnreadCountAsync(ct);

    public static Task UpdateSeenAsync() => App.Account.UpdateSeenAsync(DateTimeOffset.UtcNow);

    public static Task SubscribeAsync(string did, ActivitySubscription subscription) => App.Account.SetActivitySubscriptionAsync(did, subscription);

    public static Task<PostThread> ThreadAsync(string uri, CancellationToken ct) => App.Account.GetThreadAsync(uri, ct);

    public static IRecordWriter Writer => App.Account;

    public static Task<string?> ResolveHandleAsync(string handle) => Handles.ResolveAsync(handle);

    public static async Task<List<MutedWord>> LoadMutedWordsAsync(CancellationToken ct)
    {
        using var prefs = await App.Account.GetPreferencesAsync(ct);
        var words = MutedWords.Parse(prefs.RootElement);
        App.Store.SaveSettings(App.Store.Settings with { MutedWords = words, Content = ContentFilters.Parse(prefs.RootElement) });
        return words;
    }

    public static async Task SaveContentFiltersAsync(ContentFilters filters)
    {
        if (!Demo)
            using (var prefs = await App.Account.GetPreferencesAsync())
                await App.Account.PutPreferencesAsync(filters.Apply(prefs.RootElement));
        App.Store.SaveSettings(App.Store.Settings with { Content = filters });
    }

    public static async Task SaveMutedWordsAsync(List<MutedWord> words)
    {
        using (var prefs = await App.Account.GetPreferencesAsync())
            await App.Account.PutPreferencesAsync(MutedWords.WithWords(prefs.RootElement, words));
        App.Store.SaveSettings(App.Store.Settings with { MutedWords = words });
    }

    public static Task<(List<Profile> Profiles, string? Cursor)> ModeratedAccountsAsync(bool blocked, string? cursor, CancellationToken ct) =>
        App.Account.GetModeratedAccountsAsync(blocked, cursor, ct);
#endif

    public static async Task<List<ListMembership>> ListsWithMembershipAsync(string did, CancellationToken ct) => Demo
        ? [new($"at://{CurrentDid}/app.bsky.graph.list/1", "Rodzina", false, null), new($"at://{CurrentDid}/app.bsky.graph.list/2", "Przyjaciele z Krakowa", false, "at://x/app.bsky.graph.listitem/1"),
           new($"at://{CurrentDid}/app.bsky.graph.list/3", "Spamerzy", true, null)]
        : await App.Account.GetListsWithMembershipAsync(did, ct);

    public static async Task<List<ModerationList>> SubscribedListsAsync(bool blocked, CancellationToken ct) => Demo
        ? [blocked ? new("at://did:plc:demo/app.bsky.graph.list/b", "Boty i spam", "moderacja.example", null, false, "at://x/app.bsky.graph.listblock/1")
                   : new("at://did:plc:demo/app.bsky.graph.list/m", "Głośne konta", "ktos.example", null, true, null)]
        : await App.Account.GetSubscribedListsAsync(blocked, ct);

    public static Task UnsubscribeAsync(ModerationList list) => Demo ? Task.CompletedTask
        : list.BlockUri is { } uri ? App.Account.DeleteAsync(uri) : App.Account.MuteListAsync(list.Uri, false);

    public static Task ReportAsync(System.Text.Json.Nodes.JsonObject subject, ReportReason reason, string details) =>
        Demo ? Task.Delay(300) : App.Account.ReportAsync(subject, reason, details);

    /// <summary>Linkkarte für den Editor; die Seite wird direkt geladen, ohne fremden Dienst.</summary>
    public static Task<LinkDraft?> LinkCardAsync(string uri, CancellationToken ct) => LinkCards.FetchAsync(uri, ct);
}
