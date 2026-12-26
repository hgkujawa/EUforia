using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EUforia.Views;

/// <summary>Lädt weiter, sobald man sich dem Ende einer Liste nähert.</summary>
internal static class EndlessScroll
{
    /// <param name="more">Der Knopf zum Nachladen. Er ist nur zu sehen, wenn es mehr gibt und gerade nichts lädt, und bleibt für kurze Listen und nach Fehlern.</param>
    /// <param name="failed">Nach einem Fehler lädt nur der Knopf, sonst käme bei jeder Bewegung eine neue Anfrage.</param>
    public static void Attach(ScrollViewer scroller, Button more, Action load, Func<bool>? failed = null) => scroller.ViewChanged += (_, _) =>
    {
        // Etwa zwei Bildschirmhöhen vorher, dann sind neue Beiträge meist da, bevor man unten ankommt.
        if (scroller.VerticalOffset <= 0 || scroller.ScrollableHeight - scroller.VerticalOffset > 2 * scroller.ViewportHeight) return;
        if (more.Visibility == Visibility.Visible && failed?.Invoke() != true) load();
    };
}
