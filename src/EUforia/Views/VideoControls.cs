using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace EUforia.Views;

/// <summary>
/// Zeigt die Steuerleiste eines Videos nur, wenn man die Maus darüber bewegt, tippt oder mit der Tastatur hingeht.
/// Von selbst würde Windows sie bei jedem Start für einige Sekunden einblenden, bei kurzen Videos also fast die ganze Zeit.
/// </summary>
internal static class VideoControls
{
    /// <param name="frame">Die Fläche rund um den Player, auf der die Maus zählt.</param>
    public static void ShowOnHover(FrameworkElement frame, MediaPlayerElement player)
    {
        player.AreTransportControlsEnabled = false;
        Point? entered = null;
        var inside = false;
        var hide = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        hide.Tick += (_, _) =>
        {
            // Solange etwa der Lautstärkeregler offen ist, liegt die Maus nur scheinbar außerhalb.
            if (!inside && HasOpenMenu(frame)) return;
            hide.Stop();
            if (!inside) player.AreTransportControlsEnabled = false;
        };
        void Show()
        {
            inside = true;
            hide.Stop();
            if (!player.AreTransportControlsEnabled) player.AreTransportControlsEnabled = true;
        }
        void Leave()
        {
            inside = false;
            entered = null;
            hide.Start();
        }

        // Liegt die Maus beim Start schon still auf dem Video, bleibt es frei; erst eine Bewegung zählt.
        void OnMoved(object sender, PointerRoutedEventArgs e)
        {
            var position = e.GetCurrentPoint(frame).Position;
            entered ??= position;
            if (inside || Math.Abs(position.X - entered.Value.X) + Math.Abs(position.Y - entered.Value.Y) > 3) Show();
        }
        // Auch bereits behandelte Ereignisse, denn die Leiste verarbeitet sie selbst.
        frame.AddHandler(UIElement.PointerMovedEvent, new PointerEventHandler(OnMoved), true);
        frame.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => Show()), true);
        // Beim Tippen endet die Berührung sofort; dann blendet sich die Leiste nach einigen Sekunden selbst aus.
        frame.PointerExited += (_, e) => { if (e.Pointer.PointerDeviceType != PointerDeviceType.Touch) Leave(); };
        frame.GotFocus += (_, e) => { if (e.OriginalSource is Control { FocusState: FocusState.Keyboard }) Show(); };
        frame.LostFocus += (_, _) => { if (entered is null && inside) Leave(); };
        frame.Unloaded += (_, _) => hide.Stop();
#if DEBUG
        // "--hover" zeigt die Leiste nach vier Sekunden und lässt sie nach acht wieder verschwinden, für Tests ohne Maus.
        if (Source.Demo && Environment.GetCommandLineArgs().Contains("--hover")) _ = SimulateAsync();
        async Task SimulateAsync()
        {
            await Task.Delay(4000);
            Show();
            await Task.Delay(4000);
            Leave();
        }
#endif
    }

    private static bool HasOpenMenu(FrameworkElement frame) =>
        frame.XamlRoot is { } root && VisualTreeHelper.GetOpenPopupsForXamlRoot(root).Any(p => p.Child != frame && p.Child is not ToolTip);
}
