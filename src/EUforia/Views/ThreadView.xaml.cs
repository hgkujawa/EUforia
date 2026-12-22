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
    private bool sending;

    public ThreadView()
    {
        InitializeComponent();
        LanguageBox.ItemsSource = PostLanguages.ForWriting;
        LanguageBox.SelectedItem = PostLanguages.ForWriting.FirstOrDefault(l => l.Code == App.Store.Settings.ReplyLanguage) ?? PostLanguages.ForWriting[0];
        OnReplyChanged(this, null);
    }

    public string? Uri { get; private set; }

    public void FocusReply() => ReplyBox.Focus(FocusState.Programmatic);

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
            if (closed.IsCancellationRequested) return;
            post = thread.Post;
            foreach (var parent in thread.Parents) Parents.Children.Add(View(parent));
            Main.Child = View(thread.Post);
            shownThread = thread;
            ShowReplies();
            Composer.Visibility = thread.Post.CanReply ? Visibility.Visible : Visibility.Collapsed;
            Note.Text = !thread.Post.CanReply ? Texts.RepliesDisabled : thread.Replies.Count == 0 ? Texts.NoReplies : "";
            Note.Visibility = Note.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateLayout();
            if (thread.Parents.Count > 0) Main.StartBringIntoView(new() { VerticalAlignmentRatio = 0, AnimationDesired = false });
            if (reply && thread.Post.CanReply) FocusReply();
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
            foreach (var answer in thread.Replies.Where(r => Shown(r.Post))) waiting.Enqueue(() => Branch(answer, 0));
        else
            foreach (var answer in thread.Linear(Shown)) waiting.Enqueue(() => View(answer));
        ShowMore();
    }

    private static bool Shown(Post post) => !App.Store.Settings.HiddenPosts.Contains(post.AtUri);

    // Weiter eingerückt wird nur bis zu dieser Tiefe, damit der Text nicht zu schmal wird.
    private const int MaxIndent = 4;

    /// <summary>Ein Kommentar mit seinen Antworten darunter, eingerückt und mit einer Linie verbunden.</summary>
    private static UIElement Branch(ThreadReply reply, int depth)
    {
        var shown = reply.Replies.Where(r => Shown(r.Post)).ToList();
        var indent = shown.Count > 0 && depth < MaxIndent;
        var view = View(reply.Post, indent);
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
            var brush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["DividerStrokeColorDefaultBrush"];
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

    private static PostView View(Post post, bool lineBelow = false)
    {
        App.Actions.Refresh(post);
        return new() { LineBelow = lineBelow, Post = post };
    }

    private void ShowMore()
    {
        for (var i = 0; i < PageSize && waiting.TryDequeue(out var next); i++) Replies.Children.Add(next());
        MoreButton.Visibility = waiting.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnMore(object sender, RoutedEventArgs e) => ShowMore();

    private void OnReplyChanged(object sender, TextChangedEventArgs? e)
    {
        var length = Facets.Length(ReplyBox.Text);
        Remaining.Text = (PostActions.MaxLength - length).ToString(Texts.Culture);
        SendButton.IsEnabled = !sending && length is > 0 and <= PostActions.MaxLength;
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (post is null || sending) return;
        sending = true;
        ReplyBox.IsEnabled = SendButton.IsEnabled = ErrorBar.IsOpen = false;
        try
        {
            var language = ((PostLanguage)LanguageBox.SelectedItem).Code;
            // TextBox trennt Zeilen mit "\r".
            var answer = await App.Actions.ReplyAsync(post, ReplyBox.Text.Replace('\r', '\n'), language, await Source.OwnProfileAsync(), Source.CurrentDid!, App.Store.Settings.Interactions);
            ReplyBox.Text = "";
            Note.Visibility = Visibility.Collapsed;
            Replies.Children.Insert(0, View(answer));
            if (App.Store.Settings.ReplyLanguage != language) App.Store.SaveSettings(App.Store.Settings with { ReplyLanguage = language });
        }
        catch (Exception ex) { App.ShowError(ex); }
        finally
        {
            sending = false;
            ReplyBox.IsEnabled = true;
            OnReplyChanged(this, null);
        }
    }
}
