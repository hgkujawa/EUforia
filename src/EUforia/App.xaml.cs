using System.Net;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Windows.System;

namespace EUforia;

public partial class App : Application
{
    private static MainWindow? window;

    public static LocalStore Store { get; } = new();

    public static Account Account { get; } = new(new HttpClient(new SocketsHttpHandler
    {
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    })
    {
        Timeout = TimeSpan.FromSeconds(30),
        DefaultRequestHeaders = { { "User-Agent", "EUforia/0.1" } },
    }, Store);

    public App() => InitializeComponent();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        window = new MainWindow();
        window.Activate();
    }

    public static void BringToFront() => window?.Activate();

    public static void ShowSettings() => window?.ShowSettings();

    /// <summary>Öffnet nur Webadressen: Links in Beiträgen stammen von Fremden.</summary>
    public static async Task OpenAsync(Uri uri)
    {
        if (uri.Scheme is "https" or "http") await Launcher.LaunchUriAsync(uri);
    }

    public static string Describe(Exception e) => e switch
    {
        EUforiaException => e.Message,
        HttpRequestException => "Keine Verbindung zum Server. Bitte prüfe deine Internetverbindung.",
        TaskCanceledException => "Der Server hat nicht rechtzeitig geantwortet.",
        _ => $"Unerwarteter Fehler: {e.Message}",
    };
}
