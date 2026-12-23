using System.Net;
using System.Text;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;

namespace EUforia.Views;

/// <summary>
/// Spielt externe Medien in einer WebView2 ab und Videos von Bluesky mit dem Player von Windows. Es läuft immer nur einer.
/// Externe Medien laufen im privaten Modus: Cookies der Dienste verschwinden, sobald der Player geschlossen wird.
/// </summary>
public sealed partial class PlayerHost : ContentControl
{
    private const string Page = "https://" + Players.HostName + "/";
    private static Task<CoreWebView2Environment>? environment;
    private static PlayerHost? playing;
    private WebView2? web;
    private MediaPlayerElement? video;

    public PlayerHost()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch;
        VerticalContentAlignment = VerticalAlignment.Stretch;
        IsTabStop = false;
    }

    public event Action? Stopped;

    public async Task PlayAsync(Player player)
    {
        playing?.Stop();
        playing = this;
        var view = web = new WebView2 { DefaultBackgroundColor = Microsoft.UI.Colors.Black };
        if (player.Height is { } height)
        {
            view.Height = height;
            Content = view;
        }
        else Content = new AspectPanel { Ratio = player.Ratio, HorizontalAlignment = HorizontalAlignment.Left, Children = { view } };

        try
        {
            var shared = await (environment ??= CreateEnvironmentAsync());
            var options = shared.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            await view.EnsureCoreWebView2Async(shared, options);
            if (web != view) return;
            Prepare(view.CoreWebView2, player.Embed);
            view.CoreWebView2.Navigate(Page);
        }
        // Wurde inzwischen gestoppt, betrifft der Fehler niemanden mehr.
        catch (Exception) when (web != view) { }
        catch
        {
            environment = null;
            Stop();
            throw;
        }
    }

    public static bool InFullScreen => playing?.fullScreen is not null;

    public static bool IsWebPlaying => playing?.web is not null;

    public bool IsPlayingVideo => video is not null;

    /// <summary>Ob das laufende Video von selbst gestartet ist.</summary>
    public bool StartedItself { get; private set; }

    /// <summary>
    /// Spielt ein direkt hochgeladenes Video in einer Schleife ab. failed meldet, wenn das nicht geht.
    /// Von selbst gestartet läuft es immer ohne Ton und ohne die Medientasten zu übernehmen.
    /// </summary>
    public void PlayVideo(Uri stream, double ratio, Uri? still, bool byItself, Action failed)
    {
        playing?.Stop();
        playing = this;
        StartedItself = byItself;
        var view = video = new MediaPlayerElement
        {
            // Bis das Video geladen ist, bleibt das Standbild stehen.
            PosterSource = still is null ? null : new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(still),
            AutoPlay = true, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
            TransportControls = new() { IsZoomButtonVisible = false, IsPlaybackRateButtonVisible = false },
        };
        var player = new Windows.Media.Playback.MediaPlayer { AutoPlay = true, IsLoopingEnabled = true };
        player.IsMuted = byItself || App.Store.Settings.VideosMuted;
        if (byItself) player.CommandManager.IsEnabled = false;
#if DEBUG
        // Tests laufen ohne Ton.
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--background")) player.IsMuted = true;
#endif
        // Auch der Lautsprecher in der Steuerleiste zählt; die Wahl gilt für alle weiteren Videos.
        player.IsMutedChanged += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (video != view) return;
            var muted = player.IsMuted;
            muteChanged?.Invoke(muted);
            if (App.Store.Settings.VideosMuted != muted) App.Store.SaveSettings(App.Store.Settings with { VideosMuted = muted });
        });
        muteChanged = null;
        player.MediaFailed += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (video != view) return;
            Stop();
            failed();
        });
        player.Source = Windows.Media.Core.MediaSource.CreateFromUri(stream);
        view.SetMediaPlayer(player);
        view.DoubleTapped += (_, e) => { e.Handled = true; EnterFullScreen(view); };
        var frame = new Grid { Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black), Children = { view, ScreenButton("\uE740", Texts.FullScreen, () => EnterFullScreen(view)), MuteButton(player) } };
        VideoControls.ShowOnHover(frame, view);
        // Hochkant wäre für die Steuerleiste zu schmal, dann stehen schwarze Ränder neben dem Bild.
        Content = new AspectPanel { Ratio = Math.Max(ratio, 1), HorizontalAlignment = HorizontalAlignment.Left, Children = { frame } };
    }

    private Microsoft.UI.Xaml.Controls.Primitives.Popup? fullScreen;

    // Die Steuerung von WinUI hat kein Vollbild. Deshalb wandert der laufende Player in eine Ebene über der ganzen App.
    private void EnterFullScreen(MediaPlayerElement view)
    {
        if (fullScreen is not null || video != view || XamlRoot is not { } root || view.MediaPlayer is not { } player) return;
        view.SetMediaPlayer(null);
        var big = new MediaPlayerElement
        {
            Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
            TransportControls = new() { IsZoomButtonVisible = false, IsPlaybackRateButtonVisible = false },
        };
        big.SetMediaPlayer(player);
        var exit = ScreenButton("\uE73F", Texts.ExitFullScreen, LeaveFullScreen);
        var layer = new Grid
        {
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black), RequestedTheme = ElementTheme.Dark,
            Width = root.Size.Width, Height = root.Size.Height, Children = { big, exit, MuteButton(player) },
        };
        VideoControls.ShowOnHover(layer, big);
        big.DoubleTapped += (_, e) => { e.Handled = true; LeaveFullScreen(); };
        layer.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Windows.System.VirtualKey.Escape) return;
            e.Handled = true;
            LeaveFullScreen();
        };
        void Resize(XamlRoot sender, XamlRootChangedEventArgs args) => (layer.Width, layer.Height) = (sender.Size.Width, sender.Size.Height);
        root.Changed += Resize;
        var popup = fullScreen = new() { XamlRoot = root, Child = layer };
        popup.Closed += (_, _) => root.Changed -= Resize;
        leave = () =>
        {
            big.SetMediaPlayer(null);
            if (video == view) view.SetMediaPlayer(player);
        };
        App.SetFullScreen(true);
        popup.IsOpen = true;
        exit.Focus(FocusState.Programmatic);
    }

    private Action? leave;

    private void LeaveFullScreen()
    {
        if (fullScreen is not { } popup) return;
        fullScreen = null;
        leave?.Invoke();
        leave = null;
        popup.IsOpen = false;
        App.SetFullScreen(false);
    }

    private Action<bool>? muteChanged;

    // Links neben dem Knopf für Vollbild.
    private Button MuteButton(Windows.Media.Playback.MediaPlayer player)
    {
        var button = ScreenButton("\uE767", Texts.MuteVideo, () => player.IsMuted = !player.IsMuted);
        button.Margin = new(8, 8, 52, 8);
        void Show(bool muted)
        {
            ((FontIcon)button.Content).Glyph = muted ? "\uE74F" : "\uE767";
            var name = muted ? Texts.UnmuteVideo : Texts.MuteVideo;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
            ToolTipService.SetToolTip(button, name);
        }
        Show(player.IsMuted);
        muteChanged += Show;
        return button;
    }

    private static Button ScreenButton(string glyph, string name, Action action)
    {
        var button = new Button
        {
            Content = new FontIcon { Glyph = glyph, FontSize = 16, Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White) },
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0x90, 0, 0, 0)), BorderThickness = new(0),
            Padding = new(8), Margin = new(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        button.Click += (_, _) => action();
        return button;
    }

    private void StopVideo(MediaPlayerElement view)
    {
        LeaveFullScreen();
        video = null;
        if (playing == this) playing = null;
        var player = view.MediaPlayer;
        view.SetMediaPlayer(null);
        Content = null;
        var source = player?.Source as IDisposable;
        player?.Dispose();
        source?.Dispose();
        Stopped?.Invoke();
    }

    public void Stop()
    {
        if (video is { } film) { StopVideo(film); return; }
        if (web is not { } view) return;
        web = null;
        if (playing == this) playing = null;
        Content = null;
        view.Close();
        Stopped?.Invoke();
    }

    private static async Task<CoreWebView2Environment> CreateEnvironmentAsync() => await CoreWebView2Environment.CreateWithOptionsAsync(
        null, LocalStore.WebFolder,
        // Der Klick auf "Abspielen" genügt, im Player ist kein zweiter nötig.
        new() { AdditionalBrowserArguments = "--autoplay-policy=no-user-gesture-required" });

    private static void Prepare(CoreWebView2 core, Uri embed)
    {
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.DownloadStarting += (_, e) => e.Cancel = true;
        // Die Seite selbst bleibt, wo sie ist. Links aus dem Player öffnen sich im Browser.
        core.NavigationStarting += (_, e) => e.Cancel = e.Uri != Page;
        core.NewWindowRequested += async (_, e) =>
        {
            e.Handled = true;
            if (e.IsUserInitiated && Uri.TryCreate(e.Uri, UriKind.Absolute, out var link) && link.Scheme is "https" or "http") await App.OpenAsync(link);
        };
        // Die Dienste erlauben das Einbetten nur in einer Seite mit Adresse, diese hier gibt es nur in der App.
        core.AddWebResourceRequestedFilter(Page + "*", CoreWebView2WebResourceContext.All);
        core.WebResourceRequested += async (sender, e) =>
        {
            using var deferral = e.GetDeferral();
            var html = $$"""
                <!DOCTYPE html><meta charset="utf-8"><title>EUforia</title>
                <style>html,body,iframe {margin:0;border:0;width:100%;height:100%;display:block;overflow:hidden}</style>
                <iframe src="{{WebUtility.HtmlEncode(embed.AbsoluteUri)}}" allow="autoplay; encrypted-media" referrerpolicy="strict-origin-when-cross-origin"></iframe>
                """;
            var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(Encoding.UTF8.GetBytes(html));
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            e.Response = sender.Environment.CreateWebResourceResponse(stream, 200, "OK", "Content-Type: text/html; charset=utf-8");
            deferral.Complete();
        };
    }
}
