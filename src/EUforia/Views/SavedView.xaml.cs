using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace EUforia.Views;

/// <summary>Gespeicherte Beiträge (Lesezeichen), neueste zuerst. Nur man selbst sieht sie.</summary>
public sealed partial class SavedView : Page
{
    public SavedView() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var signedIn = Source.CurrentDid is not null;
        Hint.Text = signedIn ? Texts.NoSavedPosts : Texts.SignInForSaved;
        Hint.Visibility = Visibility.Collapsed;
        Posts.Visibility = Visibility.Visible;
        if (!signedIn) { Hint.Visibility = Visibility.Visible; Posts.Visibility = Visibility.Collapsed; Posts.Start(null); return; }
        // Gespeichert wird immer nur von einem selbst, also gilt kein Sprachfilter.
        Posts.Start(async (cursor, ct) =>
        {
            var page = await Source.SavedAsync(cursor, ct);
            if (cursor is null) DispatcherQueue.TryEnqueue(() =>
            {
                Hint.Visibility = page.Posts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                Posts.Visibility = page.Posts.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            });
            return page;
        }, filter: false);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        Posts.Start(null);
    }
}
