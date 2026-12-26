using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Media.Streaming.Adaptive;

namespace EUforia.Views;

/// <summary>
/// Spielt ein Video in einer Schleife ohne sichtbare Pause. Springt ein Player an den Anfang zurück, steht das Bild 0,1 bis 0,2 Sekunden.
/// Deshalb wartet kurz vor dem Ende ein zweiter fertig geladen am Anfang, und beide wechseln sich ab.
/// </summary>
internal sealed partial class VideoLoop : IDisposable
{
    // Bei langen Videos fällt die Pause kaum auf, das zweite Laden lohnt sich nicht.
    private static readonly TimeSpan Longest = TimeSpan.FromMinutes(1), Lead = TimeSpan.FromSeconds(5);
    private readonly DispatcherQueue queue = DispatcherQueue.GetForCurrentThread();
    private readonly Uri stream;
    private readonly bool mediaKeys;
    private MediaPlayer? waiting;
    private bool ready, preparing, disposed;

    /// <param name="mediaKeys">Ob die Medientasten der Tastatur das Video steuern.</param>
    public VideoLoop(Uri stream, bool muted, bool mediaKeys)
    {
        (this.stream, this.mediaKeys) = (stream, mediaKeys);
        Current = Create(muted);
        Current.AutoPlay = true;
        Current.CommandManager.IsEnabled = mediaKeys;
        Current.PlaybackSession.PositionChanged += OnPositionChanged;
        Current.Source = MediaSource.CreateFromUri(stream);
    }

    public MediaPlayer Current { get; private set; }

    public MediaPlayer? Waiting => ready ? waiting : null;

    /// <summary>Solange die Steuerleiste zu sehen ist, wird nicht gewechselt, sie würde sonst flackern.</summary>
    public bool ControlsShown { get; set; }

    public bool IsMuted { get => Current.IsMuted; set => Current.IsMuted = value; }

    /// <summary>Der wartende Player ist bereit, oder die beiden haben gewechselt.</summary>
    public event Action? Changed;

    public event Action<bool>? MutedChanged;

    public event Action? Failed;

    private MediaPlayer Create(bool muted)
    {
        var player = new MediaPlayer { IsMuted = muted };
        player.IsMutedChanged += (_, _) => Run(() =>
        {
            if (player != Current) return;
            if (waiting is { } other) other.IsMuted = player.IsMuted;
            MutedChanged?.Invoke(player.IsMuted);
        });
        player.MediaEnded += (_, _) => Run(() => { if (player == Current) Restart(); });
        player.MediaFailed += (_, _) => Run(() =>
        {
            if (player == Current) { Failed?.Invoke(); return; }
            // Ohne den zweiten läuft die Schleife mit kleiner Pause weiter.
            ready = false;
            waiting = null;
            Changed?.Invoke();
            Release(player);
        });
        return player;
    }

    private void Run(Action action) => queue.TryEnqueue(DispatcherQueuePriority.High, () => { if (!disposed) action(); });

    private void OnPositionChanged(MediaPlaybackSession session, object args)
    {
        var length = session.NaturalDuration;
        if (length <= TimeSpan.Zero || length > Longest || length - session.Position > Lead) return;
        session.PositionChanged -= OnPositionChanged;
        Run(() => _ = PrepareAsync());
    }

    private async Task PrepareAsync()
    {
        if (preparing) return;
        preparing = true;
        try
        {
            MediaSource source;
            // Gleich in der Qualität beginnen, die der erste erreicht hat.
            var bitrate = (Current.Source as MediaSource)?.AdaptiveMediaSource?.CurrentPlaybackBitrate ?? 0;
            var adaptive = await AdaptiveMediaSource.CreateFromUriAsync(stream);
            if (adaptive.Status == AdaptiveMediaSourceCreationStatus.Success)
            {
                if (adaptive.MediaSource.AvailableBitrates.Contains(bitrate)) adaptive.MediaSource.InitialBitrate = bitrate;
                source = MediaSource.CreateFromAdaptiveMediaSource(adaptive.MediaSource);
            }
            else source = MediaSource.CreateFromUri(stream);
            if (disposed) { source.Dispose(); return; }
            var player = waiting = Create(Current.IsMuted);
            player.AutoPlay = false;
            player.CommandManager.IsEnabled = false;
            player.MediaOpened += (_, _) => Run(() =>
            {
                if (player != waiting) return;
                ready = true;
                Changed?.Invoke();
            });
            player.Source = source;
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException or OperationCanceledException) { }
    }

    private void Restart()
    {
        var ended = Current;
        if (!ready || ControlsShown || waiting is not { } next)
        {
            ended.PlaybackSession.Position = TimeSpan.Zero;
            ended.Play();
            return;
        }
        next.Volume = ended.Volume;
        next.Play();
        (Current, waiting) = (next, ended);
        if (mediaKeys) (ended.CommandManager.IsEnabled, next.CommandManager.IsEnabled) = (false, true);
        Changed?.Invoke();
        ended.Pause();
        ended.PlaybackSession.Position = TimeSpan.Zero;
    }

    private static void Release(MediaPlayer player)
    {
        var source = player.Source as IDisposable;
        player.Dispose();
        source?.Dispose();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Release(Current);
        if (waiting is { } other) Release(other);
    }
}

/// <summary>Zeigt eine Videoschleife: vorn der laufende Player, dahinter verdeckt der wartende.</summary>
internal sealed partial class VideoLoopView : Grid
{
    // Für beide Flächen derselbe Pinsel, so gilt eine neue Einstellung sofort.
    private readonly Microsoft.UI.Xaml.Media.SolidColorBrush bar = new();
    private readonly MediaPlayerElement[] screens;
    private VideoLoop? loop;
    private int front;

    public VideoLoopView(Uri? still = null)
    {
        Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Black);
        screens = [CreateScreen(bar), CreateScreen(bar)];
        // Bis das Video geladen ist, bleibt das Standbild stehen.
        if (still is not null) screens[0].PosterSource = new Microsoft.UI.Xaml.Media.Imaging.BitmapImage(still);
        Children.Add(screens[1]);
        Children.Add(screens[0]);
        Canvas.SetZIndex(screens[0], 1);
    }

    private static MediaPlayerElement CreateScreen(Microsoft.UI.Xaml.Media.Brush bar) => new()
    {
        AreTransportControlsEnabled = false, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
        TransportControls = new()
        {
            IsZoomButtonVisible = false, IsPlaybackRateButtonVisible = false,
            Resources =
            {
                ["MediaTransportControlsPanelBackground"] = bar,
                ["MediaTransportControlsBorderBrush"] = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            },
        },
    };

    public VideoLoop? Loop
    {
        get => loop;
        set
        {
            if (loop is not null) loop.Changed -= Update;
            loop = value;
            if (loop is not null) loop.Changed += Update;
            Update();
        }
    }

    public void ShowControls(bool show)
    {
        if (loop is not null) loop.ControlsShown = show;
        if (show)
        {
            // Die Knöpfe richten sich nach dem Design: dunkel auf heller Leiste oder umgekehrt. Im Vollbild ist es immer dunkel.
            var shade = (byte)(ActualTheme == ElementTheme.Light ? 255 : 0);
            bar.Color = Windows.UI.Color.FromArgb((byte)(255 * (100 - Math.Clamp(App.Store.Settings.VideoBarTransparency, 0, 80)) / 100), shade, shade, shade);
        }
        if (screens[front].AreTransportControlsEnabled != show) screens[front].AreTransportControlsEnabled = show;
    }

    private void Update()
    {
        if (loop is null) { foreach (var screen in screens) screen.SetMediaPlayer(null); return; }
        // Der laufende Player ist schon auf der hinteren Fläche: sie kommt nach vorn.
        if (screens[1 - front].MediaPlayer == loop.Current)
        {
            front = 1 - front;
            Canvas.SetZIndex(screens[front], 1);
            Canvas.SetZIndex(screens[1 - front], 0);
            // Das Standbild würde sonst beim nächsten Warten wieder erscheinen.
            screens[1 - front].PosterSource = null;
        }
        if (screens[front].MediaPlayer != loop.Current) screens[front].SetMediaPlayer(loop.Current);
        if (screens[1 - front].MediaPlayer != loop.Waiting) screens[1 - front].SetMediaPlayer(loop.Waiting);
    }
}
