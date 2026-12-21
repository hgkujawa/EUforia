using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace EUforia.Views;

public sealed partial class SettingsView : Page
{
    private readonly bool ready;
    private CancellationTokenSource? signIn;

    public SettingsView()
    {
        InitializeComponent();
        foreach (var language in PostLanguages.Available)
        {
            var box = new CheckBox
            {
                Content = language.Name,
                Tag = language.Code,
                IsChecked = App.Store.Settings.Languages.Contains(language.Code),
            };
            box.Click += OnFilterChanged;
            LanguageList.Children.Add(box);
        }
        UnlabelledSwitch.IsOn = App.Store.Settings.ShowPostsWithoutLanguage;
        ready = true;
        ShowAccount();
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => signIn?.Cancel();

    private void ShowAccount()
    {
        var session = App.Account.Session;
        SignedOut.Visibility = session is null ? Visibility.Visible : Visibility.Collapsed;
        SignedIn.Visibility = session is null ? Visibility.Collapsed : Visibility.Visible;
        AccountHandle.Text = "@" + session?.Handle;
        AccountServer.Text = "Angemeldet über " + session?.Pds.Host;
    }

    private void OnFilterChanged(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        App.Store.SaveSettings(new()
        {
            Languages = [.. LanguageList.Children.OfType<CheckBox>().Where(b => b.IsChecked == true).Select(b => (string)b.Tag)],
            ShowPostsWithoutLanguage = UnlabelledSwitch.IsOn,
        });
    }

    private void OnHandleKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && signIn is null) OnSignIn(sender, e);
    }

    private async void OnSignIn(object sender, RoutedEventArgs e)
    {
        using var cancel = signIn = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        ShowProgress("Konto wird gesucht …");
        try
        {
            using var callback = new BrowserCallback();
            await App.Account.SignInAsync(HandleBox.Text, callback, async uri =>
            {
                ProgressText.Text = "Bitte im Browser anmelden …";
                await App.OpenAsync(uri);
            }, cancel.Token);
            App.BringToFront();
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

    private async void OnSignOut(object sender, RoutedEventArgs e)
    {
        var done = App.Account.SignOutAsync();
        ShowAccount();
        await done;
    }
}
