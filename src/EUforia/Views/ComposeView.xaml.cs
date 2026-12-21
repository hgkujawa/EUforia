using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Ein neuer Beitrag, zunächst nur Text. Links und Hashtags werden anklickbar.</summary>
public sealed partial class ComposeView : Page
{
    private bool sending;

    public ComposeView()
    {
        InitializeComponent();
        LanguageBox.ItemsSource = PostLanguages.Available;
        LanguageBox.SelectedItem = PostLanguages.Available.FirstOrDefault(l => l.Code == App.Store.Settings.ReplyLanguage) ?? PostLanguages.Available[0];
        OnTextChanged(this, null);
        ShowAuthor();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) =>
        DispatcherQueue.TryEnqueue(() => PostBox.Focus(FocusState.Programmatic));

    private async void ShowAuthor()
    {
        if (await App.TryGetProfileAsync() is not { } profile) return;
        Avatar.DisplayName = profile.Name;
        if (profile.Avatar is not null) Avatar.ProfilePicture = new BitmapImage(profile.Avatar) { DecodePixelWidth = 88 };
    }

    private void OnTextChanged(object sender, TextChangedEventArgs? e)
    {
        var length = Facets.Length(PostBox.Text);
        Remaining.Text = (PostActions.MaxLength - length).ToString(Texts.Culture);
        Remaining.Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources[
            length > PostActions.MaxLength ? "SystemFillColorCriticalBrush" : "TextFillColorSecondaryBrush"];
        SendButton.IsEnabled = !sending && length is > 0 and <= PostActions.MaxLength;
    }

    private async void OnDiscard(object sender, RoutedEventArgs e)
    {
        if (PostBox.Text.Trim().Length > 0)
        {
            if (!await Confirm.AskAsync(this, Texts.Discard, Texts.DiscardQuestion, Texts.Discard)) return;
        }
        PostBox.Text = "";
        App.GoBack();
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
            PostBox.Text = "";
            App.GoBack();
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
}
