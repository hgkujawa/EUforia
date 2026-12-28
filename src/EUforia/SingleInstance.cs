using System.Runtime.InteropServices;

namespace EUforia;

/// <summary>EUforia läuft nur einmal: ein weiterer Start holt das offene Fenster nach vorn und endet sofort.</summary>
internal static class SingleInstance
{
    // Die Version aus dem Store hat eigene Daten und zählt deshalb für sich.
#if STORE
    private const string Name = @"Local\EUforia.Store.Show";
#else
    private const string Name = @"Local\EUforia.Show";
#endif

    private static EventWaitHandle? signal;
    private static RegisteredWaitHandle? waiting;

    // Hier hinterlässt ein weiterer Start die Adresse, die das offene Fenster zeigen soll.
    private static string LinkFile => Path.Combine(Path.GetTempPath(), Name[(Name.IndexOf('\\') + 1)..] + ".link");

    /// <summary>Falsch, wenn EUforia schon läuft; das andere Fenster ist dann benachrichtigt, auf Wunsch mit einer Adresse.</summary>
    /// <param name="quiet">Das andere Fenster in Ruhe lassen.</param>
    public static bool Claim(string? link = null, bool quiet = false)
    {
        var name = Name;
#if DEBUG
        // Testfenster dürfen mehrfach laufen; --single prüft genau dieses Verhalten.
        if (Source.Demo)
        {
            if (!Environment.GetCommandLineArgs().Contains("--single")) return true;
            name += ".Demo";
        }
#endif
        signal = new EventWaitHandle(false, EventResetMode.AutoReset, name, out var first);
        if (first) return true;
        if (quiet) return false;
        // Nur der gerade gestartete Prozess darf den Vordergrund weitergeben.
        AllowSetForegroundWindow(-1);
        if (link is not null)
            try { File.WriteAllText(LinkFile, link); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        signal.Set();
        return false;
    }

    /// <summary>Ruft show auf, sobald jemand EUforia ein weiteres Mal startet, gegebenenfalls mit einer Adresse.</summary>
    public static void Listen(Action<string?> show)
    {
        if (signal is not null) waiting = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => show(TakeLink()), null, Timeout.Infinite, false);
    }

    private static string? TakeLink()
    {
        try
        {
            if (!File.Exists(LinkFile)) return null;
            // Eine liegen gebliebene Adresse von früher zählt nicht.
            var fresh = DateTime.UtcNow - File.GetLastWriteTimeUtc(LinkFile) < TimeSpan.FromSeconds(30);
            var link = fresh ? File.ReadAllText(LinkFile) : null;
            File.Delete(LinkFile);
            return link;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Gibt den Platz frei, vor einem Neustart und beim Schließen.</summary>
    public static void Release()
    {
        if (waiting is not null)
        {
            using var done = new ManualResetEvent(false);
            if (waiting.Unregister(done)) done.WaitOne(1000);
            waiting = null;
        }
        signal?.Dispose();
        signal = null;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AllowSetForegroundWindow(int process);
}
