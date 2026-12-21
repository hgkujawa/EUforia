using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web;
using EUforia.Core;

namespace EUforia;

/// <summary>Nimmt die Rückkehr aus dem Browser auf 127.0.0.1 entgegen, nur während der Anmeldung.</summary>
public sealed class BrowserCallback : ICallbackListener
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);

    public BrowserCallback()
    {
        listener.Start();
        RedirectUri = new($"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/callback");
    }

    public Uri RedirectUri { get; }

    public async Task<IReadOnlyDictionary<string, string>> WaitAsync(CancellationToken ct)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var parts = (await reader.ReadLineAsync(timeout.Token) ?? "").Split(' ');
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(timeout.Token))) { }

                var isCallback = parts is ["GET", var target, ..] && target.StartsWith("/callback?", StringComparison.Ordinal);
                await RespondAsync(stream, isCallback, timeout.Token);
                if (!isCallback) continue; // z. B. favicon.ico

                var query = HttpUtility.ParseQueryString(parts[1]["/callback?".Length..]);
                return query.AllKeys.OfType<string>().ToDictionary(k => k, k => query[k]!);
            }
            // Manche Browser öffnen vorsorglich leere Verbindungen.
            catch (Exception e) when (e is IOException || (e is OperationCanceledException && !ct.IsCancellationRequested)) { }
        }
    }

    private static async Task RespondAsync(Stream stream, bool found, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(found
            ? """
              <!doctype html><html lang="de"><meta charset="utf-8"><title>EUforia</title>
              <body style="font:18px system-ui;background:#26323d;color:#fff;display:grid;place-items:center;height:90vh">
              <p>Fertig. Du kannst diesen Tab schließen und zu EUforia zurückkehren.</p></body></html>
              """
            : "");
        var head = $"HTTP/1.1 {(found ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\n" +
                   $"Content-Length: {body.Length}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), ct);
        await stream.WriteAsync(body, ct);
    }

    public void Dispose() => listener.Dispose();
}
