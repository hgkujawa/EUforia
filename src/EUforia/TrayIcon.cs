using System.Runtime.InteropServices;
using EUforia.Core;

namespace EUforia;

/// <summary>Das Symbol im Infobereich der Taskleiste. WinUI hat dafür nichts, deshalb direkt über Windows.</summary>
internal static class TrayIcon
{
    private const uint Message = 0x8000 + 1; // WM_APP + 1
    private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private static readonly uint ButtonCreated = RegisterWindowMessage("TaskbarButtonCreated");
    // Als Feld, sonst räumte die Speicherbereinigung die Funktion weg, die Windows noch aufruft.
    private static readonly SubclassProc Hook = OnMessage;
    private static nint window, icon, numbered;
    private static int count;
    private static Action? open, quit;
    private static Action? balloonClicked;

    public static bool IsShown => window != 0;

    public static void Show(nint handle, Action onOpen, Action onQuit)
    {
        if (IsShown) return;
        (window, open, quit) = (handle, onOpen, onQuit);
        if (icon == 0) icon = Load("EUforia.ico");
        SetWindowSubclass(window, Hook, 1, 0);
        // Ohne Symbol darf sich das Fenster nicht verstecken, es käme sonst niemand mehr heran.
        if (!Add()) Remove();
    }

    /// <summary>Lädt ein Symbol aus Assets in der Größe, die der Infobereich braucht.</summary>
    public static nint Load(string name) =>
        LoadImage(0, Path.Combine(AppContext.BaseDirectory, "Assets", name), 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10);

    /// <summary>Zeigt das Symbol mit der Zahl neuer Benachrichtigungen, bei 0 ohne.</summary>
    public static void SetCount(int value)
    {
        if (value == count) return;
        count = value;
        var before = numbered;
        numbered = count == 0 ? 0 : Load($"Badge\\tray-{Math.Min(count, 10)}.ico");
        if (IsShown)
        {
            var data = Data(0x2 | 0x4 | 0x80);
            Shell_NotifyIcon(1, ref data);
        }
        if (before != 0) DestroyIcon(before);
    }

    public static void Remove()
    {
        if (!IsShown) return;
        var data = Data(0);
        Shell_NotifyIcon(2, ref data);
        RemoveWindowSubclass(window, Hook, 1);
        window = 0;
    }

    /// <summary>Hinweis am Symbol, für die Version ohne Paket. Windows zeigt ihn wie andere Benachrichtigungen.</summary>
    public static void Balloon(string title, string text, Action clicked)
    {
        if (!IsShown) return;
        balloonClicked = clicked;
        var data = Data(0x10); // NIF_INFO
        data.InfoTitle = Cut(title, 63);
        data.Info = Cut(text, 255);
        data.InfoFlags = 0x4; // eigenes Symbol
        data.BalloonIcon = icon;
        Shell_NotifyIcon(1, ref data);
    }

    // Nie mitten in einem Emoji abschneiden.
    private static string Cut(string text, int max) =>
        text.Length <= max ? text : text[..(char.IsHighSurrogate(text[max - 2]) ? max - 2 : max - 1)] + "…";

    private static bool Add()
    {
        var data = Data(0x1 | 0x2 | 0x4 | 0x80); // Nachricht, Symbol, Name, Name anzeigen
        data.CallbackMessage = Message;
        if (!Shell_NotifyIcon(0, ref data)) return false;
        data.Version = 4;
        Shell_NotifyIcon(4, ref data);
        return true;
    }

    private static NotifyIconData Data(uint flags) => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyIconData>(), Window = window, Id = 1, Flags = flags,
        Icon = numbered != 0 ? numbered : icon, Tip = count == 0 ? "EUforia" : $"EUforia ({count})", Info = "", InfoTitle = "",
    };

    private static nint OnMessage(nint handle, uint message, nint wParam, nint lParam, nuint id, nuint data)
    {
        // Nach einem Neustart des Explorers ist das Symbol weg.
        if (message == TaskbarCreated) Add();
        // Der Knopf in der Taskleiste ist neu da, auch nach dem Zurückholen: Die Zahl muss wieder daran.
        else if (message == ButtonCreated) TaskbarBadge.Apply();
        else if (message == Message)
        {
            switch ((uint)(lParam & 0xFFFF))
            {
                case 0x400 or 0x401: open?.Invoke(); break; // Klick oder Eingabetaste
                case 0x405: balloonClicked?.Invoke(); break;
                case 0x7B: ShowMenu((short)(wParam & 0xFFFF), (short)((wParam >> 16) & 0xFFFF)); break;
            }
            return 0;
        }
        return DefSubclassProc(handle, message, wParam, lParam);
    }

    private static void ShowMenu(int x, int y)
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, 1, Texts.OpenApp);
        AppendMenu(menu, 0x800, 0, null);
        AppendMenu(menu, 0, 2, Texts.QuitApp);
        SetMenuDefaultItem(menu, 1, 0);
        // Sonst bliebe das Menü offen, wenn man daneben klickt.
        SetForegroundWindow(window);
        var chosen = TrackPopupMenu(menu, 0x100 | 0x2, x, y, 0, window, 0); // Auswahl zurückgeben, rechte Maustaste
        DestroyMenu(menu);
        if (chosen == 1) open?.Invoke();
        if (chosen == 2) quit?.Invoke();
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public nint Window;
        public uint Id, Flags, CallbackMessage;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    private delegate nint SubclassProc(nint window, uint message, nint wParam, nint lParam, nuint id, nuint data);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint action, ref NotifyIconData data);
    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint window, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint window, SubclassProc proc, nuint id);
    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint window, uint message, nint wParam, nint lParam);
    [DllImport("user32.dll", EntryPoint = "RegisterWindowMessageW", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll", EntryPoint = "LoadImageW", CharSet = CharSet.Unicode)]
    private static extern nint LoadImage(nint instance, string name, uint type, int width, int height, uint flags);
    [DllImport("user32.dll")]
    private static extern int DestroyIcon(nint icon);
    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();
    [DllImport("user32.dll", EntryPoint = "AppendMenuW", CharSet = CharSet.Unicode)]
    private static extern int AppendMenu(nint menu, uint flags, nuint id, string? text);
    [DllImport("user32.dll")]
    private static extern int SetMenuDefaultItem(nint menu, uint item, uint byPosition);
    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(nint menu, uint flags, int x, int y, int reserved, nint window, nint area);
    [DllImport("user32.dll")]
    private static extern int DestroyMenu(nint menu);
    [DllImport("user32.dll")]
    private static extern int SetForegroundWindow(nint window);
}
