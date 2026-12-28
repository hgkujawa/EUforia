using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace EUforia.Views;

/// <summary>Welcher Chat geöffnet wird, wahlweise mit einem Anfang der Nachricht im Eingabefeld.</summary>
public sealed record ChatRequest(string Id, string? Draft);

/// <summary>Ein Chat: Verlauf, älteste Nachricht oben, und das Eingabefeld unten.</summary>
public sealed partial class ChatView : Page
{
    private readonly CancellationTokenSource closing = new();
    private readonly List<ChatMessage> messages = [];
    private readonly HashSet<string> known = [];
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? poll;
    private Conversation? convo;
    private string? olderCursor;
    private bool loadingOlder;
    private bool sending;
    private bool unread;

    public ChatView()
    {
        InitializeComponent();
        MessageBox.ShowFlags();
        NavigationCacheMode = NavigationCacheMode.Disabled;
    }

    public string Id { get; private set; } = "";

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        Id = e.Parameter switch { ChatRequest request => request.Id, string id => id, _ => "" };
        if (e.Parameter is ChatRequest { Draft: { } draft })
        {
            MessageBox.Text = draft;
            MessageBox.SelectionStart = draft.Length;
        }
        Progress.Visibility = Visibility.Visible;
        try
        {
            convo = await ChatSource.ConversationAsync(Id, closing.Token);
            ShowHeader();
            var page = await ChatSource.MessagesAsync(Id, null, closing.Token);
            olderCursor = page.Cursor;
            Add(page.Items);
            Render();
            ScrollToEnd();
            await MarkReadAsync();
            poll = DispatcherQueue.CreateTimer();
            poll.Interval = ChatSource.OpenChatInterval;
            poll.Tick += async (_, _) => await PollAsync();
            poll.Start();
            MessageBox.Focus(FocusState.Programmatic);
        }
        catch (Exception) when (closing.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex); }
        Progress.Visibility = Visibility.Collapsed;
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        poll?.Stop();
        closing.Cancel();
    }

    private void ShowHeader()
    {
        if (convo is null) return;
        var others = convo.Others(Source.CurrentDid);
        PictureSlot.Child = ChatsView.Picture(others[0], 36);
        TitleText.Text = convo.Title(Source.CurrentDid);
        HandleText.Text = string.Join(", ", others.Select(o => "@" + o.Handle));
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(PersonButton, TitleText.Text);
        RequestBar.Message = Texts.ChatRequestNote(TitleText.Text);
        RequestBar.IsOpen = convo.IsRequest;
    }

    // Neue Nachrichten anhängen, nur einmal je Nachricht; die Liste bleibt nach Zeit geordnet.
    private bool Add(IEnumerable<ChatMessage> items)
    {
        var added = false;
        foreach (var message in items)
            if (known.Add(message.Id)) { messages.Add(message); added = true; }
        if (added) messages.Sort((a, b) => a.SentAt.CompareTo(b.SentAt));
        return added;
    }

    private void Render()
    {
        Messages.Children.Clear();
        var own = Source.CurrentDid;
        for (var i = 0; i < messages.Count; i++)
        {
            var message = messages[i];
            var next = i + 1 < messages.Count ? messages[i + 1] : null;
            // Die Uhrzeit unter der letzten Nachricht einer Folge vom selben Absender.
            var endOfRun = next is null || next.SenderDid != message.SenderDid || next.SentAt - message.SentAt > TimeSpan.FromMinutes(10);
            Messages.Children.Add(Bubble(message, message.SenderDid == own, endOfRun));
        }
    }

    private FrameworkElement Bubble(ChatMessage message, bool mine, bool withTime)
    {
        var text = new TextBlock { TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true };
        if (message.Deleted) text.Inlines.Add(new Run { Text = Texts.MessageDeleted, FontStyle = Windows.UI.Text.FontStyle.Italic });
        else AddText(text, message.Text, mine);
        // Nur Emojis: groß und ohne Sprechblase.
        var emojis = message.Deleted ? null : Emojis.FontSize(message.Text);
        if (emojis is { } size) text.FontSize = size;
        if (mine) text.Foreground = (Brush)Application.Current.Resources["TextOnAccentFillColorPrimaryBrush"];

        var bubble = new Border
        {
            Child = text, Padding = emojis is null ? new(12, 8, 12, 8) : new(0), CornerRadius = new(16), MaxWidth = 440,
            HorizontalAlignment = mine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            Background = emojis is not null ? null : (Brush)Application.Current.Resources[mine ? "AccentFillColorDefaultBrush" : "CardBackgroundFillColorSecondaryBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"], BorderThickness = new(mine || emojis is not null ? 0 : 1),
        };
        ToolTipService.SetToolTip(bubble, message.SentAt.ToLocalTime().ToString("g", Texts.Culture));

        var menu = new MenuFlyout();
        var copy = new MenuFlyoutItem { Text = Texts.CopyText, Icon = new FontIcon { Glyph = "\uE8C8" } };
        copy.Click += (_, _) =>
        {
            var package = new DataPackage();
            package.SetText(message.Text);
            Clipboard.SetContent(package);
        };
        var delete = new MenuFlyoutItem { Text = Texts.DeleteForMe, Icon = new FontIcon { Glyph = "\uE74D" } };
        delete.Click += async (_, _) =>
        {
            try
            {
                await ChatSource.DeleteAsync(Id, message.Id);
                messages.Remove(message);
                Render();
            }
            catch (Exception ex) { ShowError(ex); }
        };
        if (!message.Deleted) menu.Items.Add(copy);
        menu.Items.Add(delete);
        bubble.ContextFlyout = menu;

        var panel = new StackPanel { Spacing = 2, Margin = new(mine ? 48 : 0, 0, mine ? 0 : 48, withTime ? 8 : 0) };
        panel.Children.Add(bubble);
        if (withTime)
            panel.Children.Add(new TextBlock
            {
                Text = PostView.Ago(message.SentAt), HorizontalAlignment = bubble.HorizontalAlignment, Margin = new(8, 0, 8, 0),
                Style = (Style)Application.Current.Resources["CaptionTextBlockStyle"], Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"],
            });
        return panel;
    }

    // Webadressen anklickbar, der Rest als Text.
    private static void AddText(TextBlock block, string text, bool mine)
    {
        var at = 0;
        foreach (var link in Facets.Links(text))
        {
            var index = text.IndexOf(link, at, StringComparison.Ordinal);
            if (index < 0) continue;
            if (index > at) block.Inlines.AddText(text[at..index]);
            var hyperlink = new Hyperlink { NavigateUri = new(link) };
            if (mine) hyperlink.Foreground = (Brush)Application.Current.Resources["TextOnAccentFillColorPrimaryBrush"];
            hyperlink.Inlines.Add(new Run { Text = link });
            block.Inlines.Add(hyperlink);
            at = index + link.Length;
        }
        if (at < text.Length) block.Inlines.AddText(text[at..]);
    }

    private async Task PollAsync()
    {
        if (sending || closing.IsCancellationRequested) return;
        // Gelesen ist eine Nachricht erst, wenn man EUforia vor sich hat; bis dahin meldet sie Windows.
        if (unread && App.IsActive) await MarkReadAsync();
        if (App.IsMinimized) return;
        try
        {
            var atEnd = Scroller.VerticalOffset >= Scroller.ScrollableHeight - 24;
            var page = await ChatSource.MessagesAsync(Id, null, closing.Token);
            if (!Add(page.Items)) return;
            Render();
            if (atEnd) ScrollToEnd();
            if (App.IsActive) await MarkReadAsync(); else unread = true;
        }
        catch { }
    }

    private async Task MarkReadAsync()
    {
        unread = false;
        try
        {
            await ChatSource.MarkReadAsync(Id);
            App.RefreshUnread();
        }
        catch { }
    }

    private async void OnScrolled(object? sender, ScrollViewerViewChangedEventArgs e)
    {
        if (Scroller.VerticalOffset > 40 || olderCursor is null || loadingOlder) return;
        loadingOlder = true;
        try
        {
            var before = Scroller.ExtentHeight;
            var page = await ChatSource.MessagesAsync(Id, olderCursor, closing.Token);
            olderCursor = page.Cursor;
            if (Add(page.Items))
            {
                Render();
                Scroller.UpdateLayout();
                // Die gelesene Stelle bleibt, wo sie war.
                Scroller.ChangeView(null, Scroller.ExtentHeight - before + Scroller.VerticalOffset, null, true);
            }
        }
        catch (Exception) when (closing.IsCancellationRequested) { }
        catch (Exception ex) { ShowError(ex); }
        loadingOlder = false;
    }

    private void ScrollToEnd()
    {
        Scroller.UpdateLayout();
        Scroller.ChangeView(null, Scroller.ScrollableHeight, null, true);
    }

    private void OnMessageChanged(object sender, TextChangedEventArgs e) =>
        SendButton.IsEnabled = !sending && MessageBox.Text.Trim().Length > 0;

    private void OnEmoji(object sender, RoutedEventArgs e) => EmojiPicker.Show(EmojiButton, MessageBox);

    // Eingabe sendet, Umschalt+Eingabe macht eine neue Zeile.
    private void OnMessageKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        var shift = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        if (shift) return;
        e.Handled = true;
        OnSend(sender, e);
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        var text = MessageBox.Text.Trim();
        if (text.Length == 0 || sending) return;
        sending = true;
        SendButton.IsEnabled = false;
        ErrorBar.IsOpen = false;
        try
        {
            if (await ChatSource.SendAsync(Id, text) is { } sent) Add([sent]);
            MessageBox.Text = "";
            // Wer antwortet, nimmt die Anfrage an.
            if (convo is { IsRequest: true }) { convo = convo with { IsRequest = false }; RequestBar.IsOpen = false; }
            Render();
            ScrollToEnd();
        }
        catch (Exception ex) { ShowError(ex); }
        sending = false;
        OnMessageChanged(MessageBox, null!);
        MessageBox.Focus(FocusState.Programmatic);
    }

    private async void OnAccept(object sender, RoutedEventArgs e)
    {
        try
        {
            await ChatSource.AcceptAsync(Id);
            if (convo is not null) convo = convo with { IsRequest = false };
            RequestBar.IsOpen = false;
        }
        catch (Exception ex) { ShowError(ex); }
    }

    private void OnPerson(object sender, RoutedEventArgs e)
    {
        if (convo?.Others(Source.CurrentDid) is [var person, ..]) App.ShowProfile(person.Did);
    }

    private void OnOptions(object sender, RoutedEventArgs e)
    {
        if (convo is null) return;
        var menu = new MenuFlyout();
        var mute = new MenuFlyoutItem
        {
            Text = convo.Muted ? Texts.UnmuteChat : Texts.MuteChat, Icon = new FontIcon { Glyph = convo.Muted ? "\uE767" : "\uE74F" },
        };
        mute.Click += async (_, _) =>
        {
            try
            {
                await ChatSource.MuteAsync(Id, !convo.Muted);
                convo = convo with { Muted = !convo.Muted };
                App.RefreshUnread();
            }
            catch (Exception ex) { ShowError(ex); }
        };
        var leave = new MenuFlyoutItem { Text = Texts.LeaveChat, Icon = new FontIcon { Glyph = "\uE89B" } };
        leave.Click += async (_, _) =>
        {
            if (!await Confirm.AskAsync(this, Texts.LeaveChat, Texts.LeaveChatQuestion, Texts.LeaveChat)) return;
            try
            {
                await ChatSource.LeaveAsync(Id);
                App.RefreshUnread();
                App.GoBack();
            }
            catch (Exception ex) { ShowError(ex); }
        };
        menu.Items.Add(mute);
        menu.Items.Add(leave);
        menu.ShowAt((FrameworkElement)sender);
    }

    private void ShowError(Exception e)
    {
        ErrorBar.Message = App.Describe(e);
        ErrorBar.IsOpen = true;
    }
}
