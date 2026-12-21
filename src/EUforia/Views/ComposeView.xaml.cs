using System.Runtime.InteropServices;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace EUforia.Views;

/// <summary>Editor für einen neuen Beitrag, als Fenster über der App. Links und Hashtags werden anklickbar.</summary>
public sealed partial class ComposeView : UserControl
{
    private bool sending;

    public ComposeView()
    {
        InitializeComponent();
        LanguageBox.ItemsSource = PostLanguages.Available;
        OnTextChanged(this, null);
    }

    public event Action? Closed;

    public void Open()
    {
        LanguageBox.SelectedItem = PostLanguages.Available.FirstOrDefault(l => l.Code == App.Store.Settings.ReplyLanguage) ?? PostLanguages.Available[0];
        ShowAuthor();
        DispatcherQueue.TryEnqueue(() => PostBox.Focus(FocusState.Programmatic));
    }

    private async void ShowAuthor()
    {
        AuthorName.Text = App.Account.Session?.Handle ?? "";
        if (await App.TryGetProfileAsync() is not { } profile) return;
        Avatar.DisplayName = profile.Name;
        AuthorName.ShowText(profile.Name);
        Avatar.ProfilePicture = profile.Avatar is null ? null : new BitmapImage(profile.Avatar) { DecodePixelWidth = 88 };
    }

    private void OnTextChanged(object sender, TextChangedEventArgs? e)
    {
        var length = Facets.Length(PostBox.Text);
        Remaining.Text = (PostActions.MaxLength - length).ToString(Texts.Culture);
        Remaining.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            length > PostActions.MaxLength ? "SystemFillColorCriticalBrush" : "TextFillColorSecondaryBrush"];
        SendButton.IsEnabled = !sending && length is > 0 and <= PostActions.MaxLength;
    }

    /// <summary>Fragt nach, wenn schon etwas geschrieben ist. Auch für Esc.</summary>
    public async void Discard()
    {
        if (sending) return;
        if (PostBox.Text.Trim().Length > 0 && !await Confirm.AskAsync(this, Texts.Discard, Texts.DiscardQuestion, Texts.Discard)) return;
        Close();
    }

    private void OnDiscard(object sender, RoutedEventArgs e) => Discard();

    private void Close()
    {
        PostBox.Text = "";
        Closed?.Invoke();
    }

    // Öffnet die Emoji-Auswahl von Windows, wie Win+Punkt.
    private void OnEmoji(object sender, RoutedEventArgs e)
    {
        PostBox.Focus(FocusState.Programmatic);
        DispatcherQueue.TryEnqueue(() =>
        {
            // Die Tasten gehen an das aktive Fenster, also nur, wenn das EUforia ist.
            if (GetForegroundWindow() != App.WindowHandle) return;
            const ushort Win = 0x5B, Period = 0xBE;
            const uint Up = 2;
            Input[] keys = [Key(Win, 0), Key(Period, 0), Key(Period, Up), Key(Win, Up)];
            SendInput((uint)keys.Length, keys, Marshal.SizeOf<Input>());
        });

        static Input Key(ushort key, uint flags) => new() { Type = 1, Keyboard = new() { Key = key, Flags = flags } };
    }

    private async void OnSend(object sender, RoutedEventArgs e)
    {
        if (sending || !SendButton.IsEnabled) return;
        sending = true;
        PostBox.IsEnabled = SendButton.IsEnabled = false;
        try
        {
            var language = ((PostLanguage)LanguageBox.SelectedItem).Code;
            // TextBox trennt Zeilen mit "\r".
            var post = await App.Actions.PublishAsync(PostBox.Text.Replace('\r', '\n'), language, null, await Source.OwnProfileAsync(), Source.CurrentDid!);
            if (App.Store.Settings.ReplyLanguage != language) App.Store.SaveSettings(App.Store.Settings with { ReplyLanguage = language });
            Close();
            App.ShowNotice(Texts.Published, Texts.ShowPost, () => App.ShowThread(post.AtUri));
        }
        catch (Exception ex) { App.ShowError(ex); }
        finally
        {
            sending = false;
            PostBox.IsEnabled = true;
            OnTextChanged(this, null);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort Key;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public nint Extra;
    }

    // Die Größe muss der des größten Eingabetyps (Maus) entsprechen.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public KeyboardInput Keyboard;
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint SendInput(uint count, Input[] inputs, int size);
}
