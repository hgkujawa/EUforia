namespace EUforia;

/// <summary>Findet die DID zu einem Handle.</summary>
public static class Handles
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10), DefaultRequestHeaders = { { "User-Agent", "EUforia/1.0.1" } } };

    /// <summary>Null, wenn es das Handle nicht gibt. Das geht ohne Anmeldung über den öffentlichen Dienst von Bluesky.</summary>
    public static async Task<string?> ResolveAsync(string handle)
    {
        using var response = await Http.GetAsync($"https://public.api.bsky.app/xrpc/com.atproto.identity.resolveHandle?handle={Uri.EscapeDataString(handle)}");
        if (!response.IsSuccessStatusCode) return null;
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.TryGetProperty("did", out var did) ? did.GetString() : null;
    }
}
