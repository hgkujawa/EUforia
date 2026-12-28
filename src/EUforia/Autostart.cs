namespace EUforia;

internal enum AutostartState { Off, On, /* In den Einstellungen von Windows ausgeschaltet; nur dort geht es wieder an. */ Blocked }

/// <summary>Start mit Windows. Im Paket über die Startaufgabe aus dem Manifest, sonst über den Eintrag "Run" des Benutzers.</summary>
internal static class Autostart
{
    private const string Argument = "--autostart";

    /// <summary>Windows hat EUforia bei der Anmeldung gestartet, nicht der Benutzer.</summary>
    public static bool StartedByWindows { get; } = ReadStart();

    private static bool ReadStart()
    {
#if STORE
        try
        {
            return Microsoft.Windows.AppLifecycle.AppInstance.GetCurrent().GetActivatedEventArgs()?.Kind
                == Microsoft.Windows.AppLifecycle.ExtendedActivationKind.StartupTask;
        }
        catch (Exception) { return false; }
#else
        return Environment.GetCommandLineArgs().Contains(Argument);
#endif
    }

    /// <summary>Beim Start mit Windows erscheint kein Fenster, solange das Symbol neben der Uhr dorthin führt und es etwas zu melden gibt.</summary>
    public static bool Hidden => StartedByWindows && App.Store.Settings.CloseToTray && Source.CurrentDid is not null;

    /// <summary>Startargumente ohne das von Windows, für einen Neustart durch den Benutzer.</summary>
    public static IEnumerable<string> OwnArguments => Environment.GetCommandLineArgs().Skip(1).Where(a => a != Argument);

#if STORE
    private const string TaskId = "EUforiaStart";

    public static async Task<AutostartState> GetAsync() =>
        Read((await Windows.ApplicationModel.StartupTask.GetAsync(TaskId)).State);

    public static async Task<AutostartState> SetAsync(bool on)
    {
        var task = await Windows.ApplicationModel.StartupTask.GetAsync(TaskId);
        if (on) return Read(await task.RequestEnableAsync());
        task.Disable();
        return Read(task.State);
    }

    private static AutostartState Read(Windows.ApplicationModel.StartupTaskState state) => state switch
    {
        Windows.ApplicationModel.StartupTaskState.Enabled or Windows.ApplicationModel.StartupTaskState.EnabledByPolicy => AutostartState.On,
        Windows.ApplicationModel.StartupTaskState.Disabled => AutostartState.Off,
        _ => AutostartState.Blocked,
    };
#else
    // Testfenster ändern nichts an Windows, außer man prüft genau das.
    private static readonly bool Fake = Source.Demo && !Environment.GetCommandLineArgs().Contains("--autostart-real");
    private static AutostartState demo = Environment.GetCommandLineArgs().Contains("--autostart-blocked") ? AutostartState.Blocked : AutostartState.Off;

    private const string Name = "EUforia";
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static string Command => $"\"{Environment.ProcessPath}\" {Argument}";

    public static Task<AutostartState> GetAsync() => Task.FromResult(Fake ? demo : Read());

    public static Task<AutostartState> SetAsync(bool on)
    {
        if (Fake) return Task.FromResult(demo == AutostartState.Blocked ? demo : demo = on ? AutostartState.On : AutostartState.Off);
        using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Run))
        {
            if (on) key.SetValue(Name, Command);
            else key.DeleteValue(Name, throwOnMissingValue: false);
        }
        return Task.FromResult(Read());
    }

    private static AutostartState Read()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run);
        // Ein Eintrag für eine EXE an einem anderen Ort startet nicht diese hier.
        if (key?.GetValue(Name) as string != Command) return AutostartState.Off;
        // Was man im Task-Manager ausschaltet, bleibt eingetragen und bekommt hier eine ungerade Zahl.
        using var approved = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Approved);
        return approved?.GetValue(Name) is byte[] { Length: > 0 } state && state[0] % 2 == 1 ? AutostartState.Blocked : AutostartState.On;
    }
#endif
}
