using System.Security.Cryptography;
using System.Text.Json;
using EUforia.Core;

namespace EUforia;

/// <summary>Speichert Einstellungen und Anmeldung unter %LOCALAPPDATA%\EUforia.</summary>
public sealed class LocalStore : ISessionStore
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EUforia");
    /// <summary>Arbeitsordner der WebView2 für externe Medien.</summary>
    public static string WebFolder { get; } = Path.Combine(Source.Demo ? Path.GetTempPath() : Folder, "EUforia.WebView2");
    private static readonly string SessionFile = Path.Combine(Folder, "session.bin");
    private static readonly string SettingsFile = Path.Combine(Folder, "settings.json");

    public AppSettings Settings { get; private set; } = LoadSettings();

    public event Action? SettingsChanged;

    public void SaveSettings(AppSettings settings)
    {
        Settings = settings;
        if (!Source.Demo) Write(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(settings));
        SettingsChanged?.Invoke();
    }

    public Session? Load()
    {
        try
        {
            if (Source.Demo) return Source.DemoSession;
            if (!File.Exists(SessionFile)) return null;
            return JsonSerializer.Deserialize<Session>(
                ProtectedData.Unprotect(File.ReadAllBytes(SessionFile), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception e) when (e is CryptographicException or JsonException or IOException) { return null; }
    }

    // Verschlüsselt mit dem Windows-Benutzerkonto: Andere Benutzer können die Datei nicht lesen.
    public void Save(Session session)
    {
        if (Source.Demo) return;
        Write(SessionFile, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(session), null, DataProtectionScope.CurrentUser));
    }

    public void Clear()
    {
        if (!Source.Demo) File.Delete(SessionFile);
    }

    private static AppSettings LoadSettings()
    {
        try
        {
            return File.Exists(SettingsFile)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllBytes(SettingsFile)) ?? new() : new();
        }
        catch (Exception e) when (e is JsonException or IOException) { return new(); }
    }

    private static void Write(string file, byte[] content)
    {
        Directory.CreateDirectory(Folder);
        var temporary = file + ".tmp";
        File.WriteAllBytes(temporary, content);
        File.Move(temporary, file, overwrite: true);
    }
}
