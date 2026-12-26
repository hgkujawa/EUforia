using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

public sealed record ThreadRequest(string Uri, bool Reply);

/// <summary>Ein Beitrag mit seiner Unterhaltung und dem Feld für eigene Kommentare. Der Sprachfilter gilt hier nicht.</summary>
public sealed partial class ThreadView : Page
{
    private const int PageSize = 30;
    private readonly CancellationTokenSource closed = new();
    // Noch nicht gezeigte Kommentare, als Baum oder als Liste.
    private readonly Queue<Func<UIElement>> waiting = [];
    private Post? post;

    public ThreadView()
    {
        InitializeComponent();
        EndlessScroll.Attach(Scroller, MoreButton, ShowMore);
        Loaded += (_, _) => ComposeView.Replied += OnReplied;
        Unloaded += (_, _) => ComposeView.Replied -= OnReplied;
        ShowOwnAvatar();
    }

    public string? Uri { get; private set; }

    /// <summary>Öffnet den Editor als Kommentar zum Beitrag.</summary>
    public void Comment() { if (post is { CanReply: true }) App.ShowCompose(replyTo: post); }

    private void OnComment(object sender, RoutedEventArgs e) => Comment();

    private async void ShowOwnAvatar()
    {
        if (await App.TryGetProfileAsync() is not { } profile) return;
        OwnAvatar.DisplayName = profile.Name;
        OwnAvatar.ProfilePicture = profile.Avatar is null ? null : new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(profile.Avatar) { DecodePixelWidth = 64 };
    }

    // Ein Kommentar zum Beitrag erscheint gleich oben, eine Antwort auf einen Kommentar an ihrer Stelle im Baum.
    private async void OnReplied(Post answer, Post parent)
    {
        if (shownThread is not { } thread || post is null) return;
        Note.Visibility = Visibility.Collapsed;
        if (parent.AtUri == post.AtUri)
        {
            Replies.Children.Insert(0, View(answer));
            return;
        }
        if (!thread.Replies.Any(r => Contains(r, parent.AtUri))) return;
        try
        {
            shownThread = LongPosts.Merge(await Source.ThreadAsync(post.AtUri, closed.Token));
            ShowReplies();
        }
        catch (Exception) { }
    }

    private static bool Contains(ThreadReply reply, string uri) => reply.Post.AtUri == uri || reply.Replies.Any(r => Contains(r, uri));

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        var request = (ThreadRequest)e.Parameter;
        Uri = request.Uri;
        // Beim Zurückgehen nicht ungefragt in das Eingabefeld springen.
        await LoadAsync(request.Uri, request.Reply && e.NavigationMode != NavigationMode.Back);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => closed.Cancel();

    private async Task LoadAsync(string uri, bool reply)
    {
        Progress.Visibility = Visibility.Visible;
        try
        {
            var thread = await Source.ThreadAsync(uri, closed.Token);
            // Ein späterer Teil eines langen Beitrags öffnet den ganzen Beitrag.
            if (LongPosts.StartOf(thread) is { } start) thread = await Source.ThreadAsync(start, closed.Token);
            thread = LongPosts.Merge(thread);
            if (closed.IsCancellationRequested) return;
            post = thread.Post;
            // Ein langer Beitrag liest sich als ein Stück: Teile nummeriert, Fortsetzungen direkt unter dem Beitrag.
            var chain = LongPosts.ChainOf(thread);
            string? Part(int position) => chain is null ? null : Texts.Part(position, chain.Count);
            for (var i = 0; i < thread.Parents.Count; i++) Parents.Children.Add(View(thread.Parents[i], part: Part(i + 1)));
            Main.Child = View(thread.Post, part: Part(chain?.Position ?? 0), main: true);
            Continuation.Children.Clear();
            if (chain is not null)
            {
                for (var i = 0; i < chain.Continuation.Count; i++)
                    Continuation.Children.Add(View(chain.Continuation[i].Post, part: Part(chain.Position + i + 1)));
                // Kommentare zu allen Teilen stehen gemeinsam darunter.
                var parts = chain.Continuation.Select(r => r.Post.AtUri).ToHashSet();
                var replies = thread.Replies.Where(r => !parts.Contains(r.Post.AtUri))
                    .Concat(chain.Continuation.SelectMany(c => c.Replies.Where(r => !parts.Contains(r.Post.AtUri))))
                    .ToList();
                thread = thread with { Replies = replies };
            }
            shownThread = thread;
            ShowReplies();
            Composer.Visibility = thread.Post.CanReply ? Visibility.Visible : Visibility.Collapsed;
            Note.Text = !thread.Post.CanReply ? Texts.RepliesDisabled : thread.Replies.Count == 0 ? Texts.NoReplies : "";
            Note.Visibility = Note.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateLayout();
            if (thread.Parents.Count > 0) Main.StartBringIntoView(new() { VerticalAlignmentRatio = 0, AnimationDesired = false });
            if (reply && thread.Post.CanReply) Comment();
        }
        catch (Exception) when (closed.IsCancellationRequested) { }
        catch (Exception e)
        {
            ErrorBar.Message = App.Describe(e);
            ErrorBar.IsOpen = true;
        }
        Progress.Visibility = Visibility.Collapsed;
    }

    private PostThread? shownThread;

    // Kommentare neu aufbauen, als Baum oder als Liste nach Zeit.
    private void ShowReplies()
    {
        if (shownThread is not { } thread) return;
        Replies.Children.Clear();
        waiting.Clear();
        var tree = App.Store.Settings.CommentTree;
        if (tree)
            // Ein Kommentar mit allen Antworten ist ein Kästchen, die Trennlinie reicht bis zum Rand.
            foreach (var answer in thread.Replies.Where(r => Shown(r.Post)))
                waiting.Enqueue(() => new Border { Child = Branch(answer, 0), BorderThickness = new(0, 0, 0, 1), BorderBrush = Divider });
        else
            foreach (var answer in thread.Linear(Shown)) waiting.Enqueue(() => View(answer, divider: true));
        ShowMore();
    }

    private static bool Shown(Post post) => !App.Store.Settings.HiddenPosts.Contains(post.AtUri) && !App.Store.Settings.Mutes(post);

    // Weiter eingerückt wird nur bis zu dieser Tiefe, damit der Text nicht zu schmal wird.
    private const int MaxIndent = 4;

    /// <summary>Ein Kommentar mit seinen Antworten darunter, eingerückt und mit einer Linie verbunden.</summary>
    private static UIElement Branch(ThreadReply reply, int depth)
    {
        var shown = reply.Replies.Where(r => Shown(r.Post)).ToList();
        var indent = shown.Count > 0 && depth < MaxIndent;
        var view = View(reply.Post, indent, divider: false);
        if (shown.Count == 0) return view;
        var panel = new StackPanel();
        panel.Children.Add(view);
        var children = new StackPanel();
        // Die Linie läuft unter dem Bild des Kommentars und biegt zu jeder Antwort ab, die auf Höhe seines Textes beginnt.
        if (indent) children.Margin = new(37, 0, 0, 0);
        for (var i = 0; i < shown.Count; i++)
        {
            var child = Branch(shown[i], depth + 1);
            if (!indent) { children.Children.Add(child); continue; }
            var row = new Grid();
            var brush = Divider;
            // Bis zur letzten Antwort geht die Linie weiter nach unten.
            if (i < shown.Count - 1)
                row.Children.Add(new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 2, Fill = brush, HorizontalAlignment = HorizontalAlignment.Left });
            row.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Data = (Microsoft.UI.Xaml.Media.Geometry)Microsoft.UI.Xaml.Markup.XamlBindingHelper.ConvertValue(
                    typeof(Microsoft.UI.Xaml.Media.Geometry), "M1,0 L1,22 Q1,34 13,34 L31,34"),
                Stroke = brush,
                StrokeThickness = 2,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
            });
            if (child is FrameworkElement element) element.Margin = new(17, 0, 0, 0);
            row.Children.Add(child);
            children.Children.Add(row);
        }
        panel.Children.Add(children);
        return panel;
    }

    private static Microsoft.UI.Xaml.Media.Brush Divider => (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"];

    private static PostView View(Post post, bool lineBelow = false, bool divider = true, string? part = null, bool main = false)
    {
        App.Actions.Refresh(post);
        return new() { LineBelow = lineBelow, NoDivider = !divider, Whole = true, IsMainPost = main, Part = part, Post = post };
    }

    private void ShowMore()
    {
        for (var i = 0; i < PageSize && waiting.TryDequeue(out var next); i++) Replies.Children.Add(next());
        MoreButton.Visibility = waiting.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnMore(object sender, RoutedEventArgs e) => ShowMore();

}
