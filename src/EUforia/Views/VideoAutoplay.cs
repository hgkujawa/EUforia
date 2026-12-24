using EUforia.Core;
using Microsoft.UI.Dispatching;
using Windows.Networking.Connectivity;

namespace EUforia.Views;

/// <summary>
/// Startet hochgeladene Videos ohne Ton, sobald sie ungefähr in der Mitte des Fensters stehen, und beendet sie, wenn sie
/// hinausrollen. Selbst gestartete Videos bleiben unberührt, solange sie zu sehen sind.
/// </summary>
internal static class VideoAutoplay
{
    private static readonly Dictionary<PostView, double> views = [];
    private static DispatcherQueueTimer? timer;

    public static void Add(PostView view)
    {
        views[view] = double.NaN;
        if (timer is null)
        {
            timer = view.DispatcherQueue.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(400);
            timer.Tick += (_, _) => Check();
        }
        timer.Start();
    }

    public static void Remove(PostView view)
    {
        views.Remove(view);
        if (views.Count == 0) timer?.Stop();
    }

    private static void Check()
    {
        if (App.IsClosed || PlayerHost.InFullScreen) return;
        var allowed = App.Store.Settings.AutoplayVideos && !App.IsCovered;
        PostView? best = null;
        var bestDistance = double.MaxValue;
        var blocked = false;
        foreach (var (view, before) in views.ToList())
        {
            if (!view.HasVideoArea) { views[view] = double.NaN; continue; }
            var (share, center) = view.VideoPosition();
            views[view] = share > 0 ? center : double.NaN;
            if (view.IsPlayingVideo)
            {
                if (view.StartedItself && (share < 0.5 || App.IsMinimized || !App.Store.Settings.AutoplayVideos)) view.StopVideo();
                // Was läuft und noch zu sehen ist, wird nicht von einem anderen Video abgelöst.
                else if (share > 0) blocked = true;
                continue;
            }
            // Erst wenn das Rollen zur Ruhe gekommen ist.
            if (!allowed || share < 0.6 || !view.CanAutoplay || !(Math.Abs(center - before) < 0.01)) continue;
            var distance = Math.Abs(center - 0.5);
            if (distance > 0.25 && !view.IsMainPost || distance >= bestDistance) continue;
            (best, bestDistance) = (view, distance);
        }
        if (blocked || best is null || PlayerHost.IsWebPlaying || IsMetered()) return;
        best.PlayVideo(byItself: true);
    }

    // Bei Verbindungen mit begrenztem Datenvolumen kostet jedes Video.
    private static bool IsMetered()
    {
        try { return NetworkInformation.GetInternetConnectionProfile()?.GetConnectionCost().NetworkCostType is NetworkCostType.Fixed or NetworkCostType.Variable; }
        catch (Exception) { return false; }
    }
}
