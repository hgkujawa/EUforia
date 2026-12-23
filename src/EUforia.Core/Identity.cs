using System.Text.Json;
using System.Text.RegularExpressions;

namespace EUforia.Core;

public sealed record Identity(string Did, string Handle, Uri Pds);

/// <summary>Fehler mit einer Meldung, die direkt angezeigt werden kann.</summary>
public class EUforiaException(string message) : Exception(message);

/// <summary>Der Server hat die Anfrage mit einem Fehler beantwortet.</summary>
public sealed class ServerException(string code) : EUforiaException(Texts.ServerError(code))
{
    public string Code { get; } = code;
}

/// <summary>Die Anmeldung gilt nicht mehr, man muss sich neu anmelden.</summary>
public sealed class SessionExpiredException()
    : EUforiaException(Texts.SessionExpired);

/// <summary>Findet zu einem Handle das Konto (DID) und den Server (PDS), auf dem es liegt.</summary>
public sealed partial class IdentityResolver(HttpClient http)
{
    public async Task<Identity> ResolveAsync(string input, CancellationToken ct = default)
    {
        var handle = input.Trim().TrimStart('@').ToLowerInvariant();
        if (!HandlePattern().IsMatch(handle))
            throw new EUforiaException(Texts.HandleIncomplete);

        var did = await ResolveHandleAsync(handle, ct);
        using var doc = JsonDocument.Parse(await http.GetStringAsync(DidDocumentUri(did), ct));
        var root = doc.RootElement;

        // Gegenprobe: Das DID-Dokument muss das Handle ebenfalls nennen.
        var claimed = root.TryGetProperty("alsoKnownAs", out var aka)
            && aka.EnumerateArray().Any(a => string.Equals(a.GetString(), $"at://{handle}", StringComparison.OrdinalIgnoreCase));
        if (root.GetProperty("id").GetString() != did || !claimed)
            throw new EUforiaException(Texts.HandleNotLinked(handle));

        foreach (var service in root.GetProperty("service").EnumerateArray())
        {
            if (service.GetProperty("id").GetString()!.EndsWith("#atproto_pds", StringComparison.Ordinal)
                && Uri.TryCreate(service.GetProperty("serviceEndpoint").GetString(), UriKind.Absolute, out var pds)
                && pds.Scheme == Uri.UriSchemeHttps)
                return new(did, handle, pds);
        }
        throw new EUforiaException(Texts.NoServer(handle));
    }

    private async Task<string> ResolveHandleAsync(string handle, CancellationToken ct)
    {
        try
        {
            using var response = await http.GetAsync($"https://{handle}/.well-known/atproto-did", ct);
            if (response.IsSuccessStatusCode)
            {
                var did = (await response.Content.ReadAsStringAsync(ct)).Trim();
                if (DidPattern().IsMatch(did)) return did;
            }
        }
        catch (HttpRequestException) { /* Eigene Domains nutzen oft nur einen DNS-Eintrag, den löst der Dienst unten auf. */ }

        using var fallback = await http.GetAsync(
            $"https://public.api.bsky.app/xrpc/com.atproto.identity.resolveHandle?handle={Uri.EscapeDataString(handle)}", ct);
        if (fallback.IsSuccessStatusCode)
        {
            using var json = JsonDocument.Parse(await fallback.Content.ReadAsStringAsync(ct));
            if (json.RootElement.GetProperty("did").GetString() is { } did && DidPattern().IsMatch(did)) return did;
        }
        throw new EUforiaException(Texts.HandleNotFound(handle));
    }

    private static Uri DidDocumentUri(string did) => did.StartsWith("did:plc:", StringComparison.Ordinal)
        ? new($"https://plc.directory/{did}")
        : new($"https://{did["did:web:".Length..]}/.well-known/did.json");

    [GeneratedRegex(@"^([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]([a-z0-9-]{0,61}[a-z0-9])?$")]
    private static partial Regex HandlePattern();

    [GeneratedRegex(@"^did:(plc:[a-z2-7]{24}|web:[a-z0-9.-]+)$")]
    private static partial Regex DidPattern();
}
