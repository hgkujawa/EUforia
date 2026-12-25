using System.Runtime.InteropServices;

namespace EUforia;

/// <summary>Die Zahl neuer Benachrichtigungen am Symbol in der Taskleiste und im Infobereich.</summary>
internal static class TaskbarBadge
{
    private static int count;

    public static void Set(int value)
    {
        TrayIcon.SetCount(value);
        if (value == count) return;
        count = value;
        Apply();
    }

    /// <summary>Die Ecke des Symbols vergisst Windows, sobald das Fenster aus der Taskleiste verschwindet.</summary>
    public static void Apply()
    {
#if STORE
        // Im Paket zeichnet Windows die Zahl selbst, auch am angehefteten Symbol bei verstecktem Fenster.
        try
        {
            var updater = Windows.UI.Notifications.BadgeUpdateManager.CreateBadgeUpdaterForApplication();
            if (count == 0) { updater.Clear(); return; }
            var xml = new Windows.Data.Xml.Dom.XmlDocument();
            xml.LoadXml($"<badge value=\"{count}\"/>");
            updater.Update(new(xml));
        }
        catch (Exception) { }
#else
        if (App.WindowHandle is not (not 0 and var window)) return;
        try
        {
            taskbar ??= (ITaskbarList3)new TaskbarList();
            var icon = count == 0 ? 0 : TrayIcon.Load($"Badge\\overlay-{Math.Min(count, 10)}.ico");
            taskbar.SetOverlayIcon(window, icon, count == 0 ? null : count.ToString());
            // Windows behält eine Kopie.
            if (icon != 0) DestroyIcon(icon);
        }
        catch (COMException) { }
#endif
    }

#if !STORE
    private static ITaskbarList3? taskbar;

    [DllImport("user32.dll")]
    private static extern int DestroyIcon(nint icon);

    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090")]
    private class TaskbarList;

    // Nur die letzte Methode wird gebraucht, die übrigen halten ihren Platz.
    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit(); void AddTab(nint a); void DeleteTab(nint a); void ActivateTab(nint a); void SetActiveAlt(nint a);
        void MarkFullscreenWindow(nint a, int b);
        void SetProgressValue(nint a, ulong b, ulong c); void SetProgressState(nint a, int b);
        void RegisterTab(nint a, nint b); void UnregisterTab(nint a); void SetTabOrder(nint a, nint b); void SetTabActive(nint a, nint b, uint c);
        void ThumbBarAddButtons(nint a, uint b, nint c); void ThumbBarUpdateButtons(nint a, uint b, nint c); void ThumbBarSetImageList(nint a, nint b);
        void SetOverlayIcon(nint window, nint icon, [MarshalAs(UnmanagedType.LPWStr)] string? text);
    }
#endif
}
