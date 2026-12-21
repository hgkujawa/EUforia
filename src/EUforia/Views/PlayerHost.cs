using System.Net;
using System.Text;
using EUforia.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Streams;

namespace EUforia.Views;

/// <summary>
/// Spielt externe Medien in einer WebView2 ab. Es läuft immer nur ein Player, und zwar im privaten Modus:
/// Cookies der Dienste verschwinden, sobald er geschlossen wird.
/// </summary>
public sealed partial class PlayerHost : ContentControl
{
    private const string Page = "https://" + Players.HostName + "/";
    private static Task<CoreWebView2Environment>? environment;
    private static PlayerHost? playing;
    private WebView2? web;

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

    public void Stop()
    {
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
