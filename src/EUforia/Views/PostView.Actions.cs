using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace EUforia.Views;

/// <summary>Die Zeile unter dem Beitrag: Kommentare, Weitergeben, Like und Menü.</summary>
public sealed partial class PostView
{
    private PostState? state;

    // Nur solange die Ansicht im Fenster ist, sonst hielte der gemeinsame Stand sie im Speicher.
    private void Watch(PostState? next)
    {
        if (state is not null) state.Changed -= ShowState;
        state = next;
        if (state is null) return;
        state.Changed += ShowState;
        ShowState();
    }

    private void ShowState()
    {
        if (state is null) return;
        Visibility = state.IsDeleted || state.IsHidden ? Visibility.Collapsed : Visibility.Visible;
        var liked = state.LikeUri is not null;
        var reposted = state.RepostUri is not null;
        ShowButton(CommentButton, CommentCount, state.Replies, Texts.Comment(state.Replies));
        ShowButton(RepostButton, RepostCount, state.Reposts, reposted ? Texts.UndoRepost(state.Reposts) : Texts.Repost(state.Reposts));
        ShowButton(LikeButton, LikeCount, state.Likes, liked ? Texts.Unlike(state.Likes) : Texts.Like(state.Likes));
        LikeIcon.Glyph = liked ? "\uEB52" : "\uEB51";
        Highlight(LikeButton, liked, "SystemFillColorCriticalBrush");
        Highlight(RepostButton, reposted, "SystemFillColorSuccessBrush");
    }

    private static void ShowButton(Button button, TextBlock text, long count, string name)
    {
        text.Text = Texts.Count(count);
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
    }

    private static void Highlight(Button button, bool on, string brush) =>
        button.Foreground = (Brush)Application.Current.Resources[on ? brush : "TextFillColorSecondaryBrush"];

    private void OnComment(object sender, RoutedEventArgs e) { if (Post is Post post) App.ShowCompose(replyTo: post); }

    private void OnRepost(object sender, RoutedEventArgs e)
    {
        if (Post is not Post post) return;
        var reposted = App.Actions.StateOf(post).RepostUri is not null;
        var repost = new MenuFlyoutItem { Text = reposted ? Texts.UndoRepostAction : Texts.RepostAction, Icon = new FontIcon { Glyph = "\uE8EE" } };
        repost.Click += (_, _) => Run(App.Actions.ToggleRepostAsync);
        var quote = new MenuFlyoutItem
        {
            Text = post.CanQuote ? Texts.QuoteAction : Texts.QuoteDisabled, IsEnabled = post.CanQuote, Icon = new FontIcon { Glyph = "\uE9B2" },
        };
        quote.Click += (_, _) => App.ShowCompose(quote: post);
        var menu = new MenuFlyout();
        menu.Items.Add(repost);
        menu.Items.Add(quote);
        menu.ShowAt(RepostButton);
    }

    private void OnLike(object sender, RoutedEventArgs e) => Run(App.Actions.ToggleLikeAsync);

    private async void Run(Func<Post, Task> action)
    {
        if (Post is not Post post) return;
        try { await action(post); }
        catch (Exception e) { App.ShowError(e); }
    }

    // whole ist der gezeigte Beitrag, post der Teil, der geändert wird; bei kurzen Beiträgen sind beide gleich.
    private async Task EditAsync(Post whole, Post post)
    {
        if (XamlRoot is null) return;
        var box = new TextBox
        {
            // Vor dem Text, sonst ginge alles nach dem ersten Zeilenumbruch verloren.
            AcceptsReturn = true,
            Text = post.EditableText, TextWrapping = TextWrapping.Wrap,
            MinHeight = 140, MaxHeight = 320, Width = 460,
        };
        ScrollViewer.SetVerticalScrollBarVisibility(box, ScrollBarVisibility.Auto);
        MentionPopup.Attach(box);
        var count = new TextBlock { HorizontalAlignment = HorizontalAlignment.Right, Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"] };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap, Visibility = Visibility.Collapsed, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorCriticalBrush"] };
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = Texts.EditNote, TextWrapping = TextWrapping.Wrap, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });
        panel.Children.Add(box);
        panel.Children.Add(count);
        panel.Children.Add(error);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, RequestedTheme = ActualTheme, Title = Texts.EditPost, Content = panel,
            PrimaryButtonText = Texts.Save, CloseButtonText = Texts.Cancel, DefaultButton = ContentDialogButton.Primary,
        };
        void Count()
        {
            var length = Facets.Length(box.Text);
            count.Text = $"{length} / {PostActions.MaxLength}";
            dialog.IsPrimaryButtonEnabled = length is > 0 and <= PostActions.MaxLength;
        }
        box.TextChanged += (_, _) => Count();
        Count();
        Post? changed = null;
        dialog.PrimaryButtonClick += async (_, args) =>
        {
            var wait = args.GetDeferral();
            try
            {
                dialog.IsPrimaryButtonEnabled = false;
                error.Visibility = Visibility.Collapsed;
                changed = await Source.EditPostAsync(post, box.Text);
            }
            catch (Exception e)
            {
                error.Text = App.Describe(e);
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
                Count();
            }
            finally { wait.Complete(); }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || changed is null) return;
        Post = post.AtUri == whole.AtUri
            ? whole with { Text = changed.Text, Cid = changed.Cid, EditedAt = changed.EditedAt }
            : whole with { Continuation = [.. whole.Continuation.Select(p => p.AtUri == post.AtUri ? changed : p)] };
        App.ShowNotice(Texts.PostEdited);
    }

    private void OnMenu(object sender, RoutedEventArgs e)
    {
        if (Post is not Post post) return;
        var menu = new MenuFlyout();
        if (post.Text.Count > 0) Add(Texts.CopyText, "\uE8C8", () => Copy(string.Concat(post.FullText.Select(t => t.Text))));
        if (Translator.HasText(post)) Add(Texts.Translate, "\uF2B7", async () => await App.OpenAsync(Translator.ToDeepL(post)));
        Add(Texts.CopyLink, "\uE71B", () => Copy(post.WebUri.ToString()));
        Add(Texts.OpenInBrowserMenu, "\uE8A7", async () => await App.OpenAsync(post.WebUri));
        if (Source.CurrentDid is not null)
        {
            var saved = Source.IsSaved(post);
            Add(saved ? Texts.UnsavePost : Texts.SavePost, saved ? "\uE735" : "\uE734", () => Run(async p =>
            {
                await Source.SaveAsync(p, !saved);
                if (!saved) App.ShowNotice(Texts.PostSaved, Texts.Undo, async () => await Source.SaveAsync(p, false));
            }));
        }
        if (Source.CurrentDid is not null && Handles.RatingServiceOf(post.FeedUri) is { } service)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            Add(Texts.MoreLikeThis, "\uE76E", () => Rate(post, true, service));
            Add(Texts.LessLikeThis, "\uEB90", () => Rate(post, false, service));
        }
        if (post.AuthorDid == Source.CurrentDid)
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            // Bearbeiten geht einmal, in den ersten fünf Minuten.
            Post[] parts = [post, .. post.Continuation];
            for (var i = 0; i < parts.Length; i++)
            {
                var part = parts[i];
                if (part.EditedAt is not null || part.IndexedAt is not { } indexed) continue;
                var left = TimeSpan.FromMinutes(5) - (DateTimeOffset.UtcNow - indexed);
                if (left <= TimeSpan.Zero || left > TimeSpan.FromMinutes(5)) continue;
                Add(parts.Length == 1 ? Texts.EditTimeLeft(left) : Texts.EditPart(i + 1, left), "\uE70F", () => Run(whole => EditAsync(whole, part)));
            }
            var pinned = App.Actions.StateOf(post).IsPinned;
            Add(pinned ? Texts.UnpinFromProfile : Texts.PinToProfile, pinned ? "\uE77A" : "\uE718", () => Run(App.Actions.TogglePinAsync));
            Add(Texts.DeletePost, "\uE74D", () => ConfirmDelete(post));
        }
        else
        {
            menu.Items.Add(new MenuFlyoutSeparator());
            Add(Texts.HidePost, "\uED1A", () => Hide(post));
            var muted = App.Actions.IsMuted(post);
            Add(muted ? Texts.UnmuteAccount : Texts.MuteAccount, muted ? "\uE767" : "\uE74F", () => Run(p => Mute(p, !muted)));
            if (Source.CurrentDid is not null)
                Add(Texts.ReportPost, "\uE7C1", async () => await ModerationDialogs.ReportAsync(this, Texts.ReportPost, null, new(post.AtUri, post.Cid)));
        }
        menu.ShowAt(MenuButton, new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight });

        void Add(string text, string glyph, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
    }

    private static async void Rate(Post post, bool more, string service)
    {
        if (!Source.CanRateFeeds)
        {
            App.ShowNotice(Texts.FeedRatingNeedsSignIn, Texts.GoToSignIn, () => App.ShowSignIn(adding: true));
            return;
        }
        try
        {
            await Source.RateAsync(post, more, service);
            App.ShowNotice(Texts.FeedRated);
        }
        catch (Exception e) { App.ShowError(e); }
    }

    private static void Hide(Post post)
    {
        Set(true);
        App.ShowUndo(Texts.PostHidden, () => { Set(false); return Task.CompletedTask; });

        void Set(bool hide)
        {
            App.Store.SaveSettings(App.Store.Settings.Hide(post.AtUri, hide));
            App.Actions.Hide(post, hide);
        }
    }

    private static async Task Mute(Post post, bool mute)
    {
        await App.Actions.MuteAsync(post, mute);
        if (mute) App.ShowUndo(Texts.AccountMuted(post.AuthorName), () => App.Actions.MuteAsync(post, false));
    }

    private async void ConfirmDelete(Post post)
    {
        if (!await Confirm.AskAsync(this, Texts.DeletePost, post.Continuation.Count == 0 ? Texts.DeleteQuestion : Texts.DeleteLongQuestion(post.Continuation.Count + 1), Texts.Delete)) return;
        try { await App.Actions.DeleteAsync(post); }
        catch (Exception e) { App.ShowError(e); }
    }

    private static void Copy(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
    }
}
