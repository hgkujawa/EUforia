using System.Security.Cryptography;
using System.Text.Json;
using EUforia.Core;

namespace EUforia;

/// <summary>Speichert Einstellungen und Anmeldung unter %LOCALAPPDATA%\EUforia.</summary>
public sealed class LocalStore : ISessionStore
{
    private static readonly string Folder =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            // Das Testpaket hat einen eigenen Ordner, damit es nie an die Anmeldung der echten App kommt.
            Environment.ProcessPath?.Contains(@"\EUforia.Test_") == true ? "EUforia.Test" : "EUforia");
    /// <summary>Arbeitsordner der WebView2 für externe Medien.</summary>
    public static string WebFolder { get; } = Path.Combine(Source.Demo ? Path.GetTempPath() : Folder, "EUforia.WebView2");
    // Bis Version 1.0.1 gab es nur eine Anmeldung; sie wird beim ersten Start in die Liste übernommen.
    private static readonly string OldSessionFile = Path.Combine(Folder, "session.bin");
    private static readonly string SessionsFile = Path.Combine(Folder, "sessions.bin");
    private static readonly string SettingsFile = Path.Combine(Folder, "settings.json");

    public AppSettings Settings { get; private set; } = LoadSettings();

    public event Action? SettingsChanged;

    public void SaveSettings(AppSettings settings)
    {
        Settings = settings;
        if (!Source.Demo) Write(SettingsFile, JsonSerializer.SerializeToUtf8Bytes(settings));
        SettingsChanged?.Invoke();
    }

    private SessionList? sessions;

    private SessionList Sessions => sessions ??= Source.Demo ? Source.DemoSessions : LoadSessions();

    public Session? Load() => Sessions.Current;

    public IReadOnlyList<Session> Saved => Sessions.Sessions;

    public void Save(Session session) => Store(Sessions.With(session));

    public void Clear()
    {
        if (Sessions.Active is { } did) Store(Sessions.Without(did));
    }

    private static SessionList LoadSessions()
    {
        try
        {
            if (File.Exists(SessionsFile)) return JsonSerializer.Deserialize<SessionList>(Unprotect(SessionsFile)) ?? new();
            if (File.Exists(OldSessionFile) && JsonSerializer.Deserialize<Session>(Unprotect(OldSessionFile)) is { } old) return new SessionList().With(old);
        }
        catch (Exception e) when (e is CryptographicException or JsonException or IOException) { }
        return new();
    }

    // Verschlüsselt mit dem Windows-Benutzerkonto: Andere Benutzer können die Datei nicht lesen.
    private void Store(SessionList list)
    {
        sessions = list;
        if (Source.Demo) return;
        Write(SessionsFile, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(list), null, DataProtectionScope.CurrentUser));
        if (File.Exists(OldSessionFile)) File.Delete(OldSessionFile);
    }

    private static byte[] Unprotect(string file) => ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser);

    /// <summary>
    /// Angeheftete Feeds, Entwürfe und ausgeblendete Beiträge gehören zum Konto: beim Wechsel werden die des
    /// bisherigen Kontos beiseitegelegt und die des neuen geholt. Ohne Anmeldung bleiben die zuletzt gültigen.
    /// </summary>
    public void UseAccount(string? did)
    {
        var settings = Settings;
        if (did is null || did == settings.AccountDid) return;
        // Erster Start mit dieser Version: die vorhandenen Werte gehören dem angemeldeten Konto.
        if (settings.AccountDid is null) { SaveSettings(settings with { AccountDid = did }); return; }
        var accounts = new Dictionary<string, AccountState>(settings.Accounts)
        {
            [settings.AccountDid] = new(settings.Feeds, settings.Drafts, settings.HiddenPosts)
            {
                MutedWords = settings.MutedWords, Content = settings.Content, LastFeed = settings.LastFeed,
            },
        };
        var next = accounts.Remove(did, out var saved) ? saved : new AccountState([PinnedFeed.ForYou], [], []);
        SaveSettings(settings with
        {
            AccountDid = did, Accounts = accounts, Feeds = next.Feeds, Drafts = next.Drafts, HiddenPosts = next.HiddenPosts,
            MutedWords = next.MutedWords, Content = next.Content, LastFeed = next.LastFeed,
        });
    }

    /// <summary>Nach dem Abmelden eines Kontos: seine beiseitegelegten Werte verwerfen.</summary>
    public void ForgetAccount(string did)
    {
        if (Settings.Accounts.ContainsKey(did))
            SaveSettings(Settings with { Accounts = new(Settings.Accounts.Where(a => a.Key != did)) });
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
