using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EUforia.Core;

/// <summary>Bindet die Zugangstokens an einen Schlüssel, der nur in dieser App liegt (RFC 9449).</summary>
public sealed class DpopKey : IDisposable
{
    private readonly ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

    public DpopKey() { }

    public DpopKey(string exported) => key.ImportPkcs8PrivateKey(Convert.FromBase64String(exported), out _);

    public string Export() => Convert.ToBase64String(key.ExportPkcs8PrivateKey());

    public string CreateProof(HttpMethod method, Uri uri, string? nonce, string? accessToken)
    {
        var point = key.ExportParameters(false).Q;
        var header = new Dictionary<string, object>
        {
            ["typ"] = "dpop+jwt",
            ["alg"] = "ES256",
            ["jwk"] = new Dictionary<string, string>
            {
                ["kty"] = "EC",
                ["crv"] = "P-256",
                ["x"] = Base64Url.EncodeToString(point.X),
                ["y"] = Base64Url.EncodeToString(point.Y),
            },
        };
        var payload = new Dictionary<string, object>
        {
            ["jti"] = RandomToken(16),
            ["htm"] = method.Method,
            ["htu"] = uri.GetLeftPart(UriPartial.Path),
            ["iat"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        if (nonce is not null) payload["nonce"] = nonce;
        if (accessToken is not null) payload["ath"] = Sha256(accessToken);

        var unsigned = $"{Encode(header)}.{Encode(payload)}";
        var signature = key.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256);
        return $"{unsigned}.{Base64Url.EncodeToString(signature)}";
    }

    public static string RandomToken(int bytes = 32) => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(bytes));

    public static string Sha256(string value) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(value)));

    private static string Encode(object value) => Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(value));

    public void Dispose() => key.Dispose();
}
