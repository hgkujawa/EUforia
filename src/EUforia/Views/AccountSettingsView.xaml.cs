using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace EUforia.Views;

public sealed partial class AccountSettingsView : Page
{
    private CancellationTokenSource? signIn;

    public AccountSettingsView()
    {
        InitializeComponent();
        HandleBox.Text = App.Account.PreviousHandle ?? "";
        ShowAccount();
    }

    // Beim Hinzufügen eines Kontos die Anmeldung zeigen, obwohl schon eines angemeldet ist.
    private bool adding;

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        adding = e.Parameter is true;
        if (adding) HandleBox.Text = "";
        ShowAccount();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => signIn?.Cancel();

    private void ShowAccount()
    {
        var session = adding ? null : App.Account.Session;
        SignedOut.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
        SignedIn.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        AccountHandle.Text = "@" + session?.Handle;
        AccountServer.Text = Texts.SignedInVia(session?.Pds.Host ?? "");
    }

    private void OnHandleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && signIn is null) OnSignIn(sender, e);
    }

    private async void OnSignIn(object sender, RoutedEventArgs e)
    {
        using var cancel = signIn = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        ShowProgress(Texts.LookingUpAccount);
        try
        {
            using var callback = new BrowserCallback();
            await App.Account.SignInAsync(HandleBox.Text, callback, async uri =>
            {
                ProgressText.Text = Texts.ContinueInBrowser;
                await App.OpenAsync(uri);
            }, cancel.Token);
            adding = false;
            App.BringToFront();
            App.ShowHome();
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested) { }
        catch (Exception ex)
        {
            ErrorBar.Message = App.Describe(ex);
            ErrorBar.IsOpen = true;
        }
        finally
        {
            signIn = null;
            ShowProgress(null);
            ShowAccount();
        }
    }

    private void ShowProgress(string? text)
    {
        var busy = text is not null;
        if (busy) ErrorBar.IsOpen = false;
        Progress.IsActive = busy;
        ProgressText.Text = text ?? "";
        SignInButton.IsEnabled = HandleBox.IsEnabled = !busy;
        CancelButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCancel(object sender, RoutedEventArgs e) => signIn?.Cancel();
}
