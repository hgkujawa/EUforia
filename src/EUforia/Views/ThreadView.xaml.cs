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
    private readonly Queue<Post> waiting = [];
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
            foreach (var answer in thread.Replies.Where(r => !App.Store.Settings.HiddenPosts.Contains(r.AtUri))) waiting.Enqueue(answer);
            ShowMore();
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

    private static PostView View(Post post)
    {
        App.Actions.Refresh(post);
        return new() { Post = post };
    }

    private void ShowMore()
    {
        for (var i = 0; i < PageSize && waiting.TryDequeue(out var next); i++) Replies.Children.Add(View(next));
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
