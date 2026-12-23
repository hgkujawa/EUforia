using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

public sealed partial class AboutView : Page
{
    public AboutView()
    {
        InitializeComponent();
        VersionText.Text = Texts.Version(typeof(App).Assembly.GetName().Version!.ToString(3));
        UpdateButton.Visibility = StoreUpdates.Available ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnUpdates(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        try
        {
            if (await StoreUpdates.CheckAsync()) App.ShowNotice(Texts.UpdateAvailable, Texts.OpenStore, async () => await StoreUpdates.OpenStoreAsync());
            else App.ShowNotice(Texts.UpToDate);
        }
        catch (Exception) { App.ShowNotice(Texts.UpdateCheckFailed); }
        UpdateButton.IsEnabled = true;
    }

    private async void OnFeedbackChat(object sender, RoutedEventArgs e)
    {
        ((Button)sender).IsEnabled = false;
        await App.SendFeedbackByChatAsync();
        ((Button)sender).IsEnabled = true;
    }

    private async void OnFeedbackMail(object sender, RoutedEventArgs e) => await App.SendFeedbackByMailAsync();
}
