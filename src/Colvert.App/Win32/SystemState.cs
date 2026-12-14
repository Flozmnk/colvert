using System.Diagnostics;
using System.Runtime.InteropServices;
using Colvert.Core.Geometry;

namespace Colvert.App.Win32;

public enum NotificationState { Normal, Busy, FullscreenD3D, Presentation, Other }

/// <summary>Ce que fait Flo : plein écran, inactivité, curseur, appli au premier plan.</summary>
public static class SystemState
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
    };

    public static NotificationState QueryNotificationState()
    {
        if (Native.SHQueryUserNotificationState(out int s) != 0) return NotificationState.Other;
        return s switch
        {
            2 => NotificationState.Busy,
            3 => NotificationState.FullscreenD3D,
            4 => NotificationState.Presentation,
            5 => NotificationState.Normal,
            _ => NotificationState.Other,
        };
    }

    /// <summary>La fenêtre au premier plan couvre-t-elle tout son écran (vidéo, jeu, F11) ?</summary>
    public static bool ForegroundCoversItsMonitor(IReadOnlyCollection<IntPtr> ownWindows)
    {
        var fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero || ownWindows.Contains(fg)) return false;
        if (ShellClasses.Contains(Native.ClassName(fg))) return false;
        if (!WindowSensor.TryGetBounds(fg, out var r)) return false;

        var hMon = Native.MonitorFromWindow(fg, Native.MONITOR_DEFAULTTONEAREST);
        var info = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
        if (!Native.GetMonitorInfo(hMon, ref info)) return false;
        var m = info.rcMonitor;
        return r.Covers(new RectI(m.Left, m.Top, m.Right, m.Bottom));
    }

    /// <summary>La fenêtre au premier plan (hors bureau, barre des tâches et fenêtres de Colvert), ou null.</summary>
    public static (long Id, RectI Bounds)? ForegroundWindow(IReadOnlyCollection<IntPtr> ownWindows)
    {
        var fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero || ownWindows.Contains(fg) || Native.IsIconic(fg)) return null;
        if (ShellClasses.Contains(Native.ClassName(fg))) return null;
        if (!WindowSensor.TryGetBounds(fg, out var r)) return null;
        return (fg.ToInt64(), r);
    }

    public static string? ForegroundTitle()
    {
        var fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero) return null;
        var sb = new System.Text.StringBuilder(512);
        Native.GetWindowText(fg, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>Pousse doucement une fenêtre de <paramref name="dx"/> pixels (mode taquin). Faux si impossible.</summary>
    public static bool NudgeWindow(long id, int dx)
    {
        var h = new IntPtr(id);
        if (Native.IsZoomed(h) || !Native.GetWindowRect(h, out var r)) return false;
        return Native.SetWindowPos(h, IntPtr.Zero, r.Left + dx, r.Top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    public static bool IsMaximized(long id) => Native.IsZoomed(new IntPtr(id));

    public static TimeSpan IdleTime()
    {
        var info = new Native.LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<Native.LASTINPUTINFO>() };
        if (!Native.GetLastInputInfo(ref info)) return TimeSpan.Zero;
        uint idleMs = unchecked((uint)Environment.TickCount - info.dwTime);
        return TimeSpan.FromMilliseconds(idleMs);
    }

    public static (int x, int y) CursorPos() =>
        Native.GetCursorPos(out var p) ? (p.X, p.Y) : (0, 0);

    /// <summary>Nom du processus de la fenêtre au premier plan (« spotify », « chrome »…), pour l'étape 3.</summary>
    public static string? ForegroundProcessName()
    {
        try
        {
            var fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero) return null;
            Native.GetWindowThreadProcessId(fg, out uint pid);
            using var p = Process.GetProcessById((int)pid);
            return p.ProcessName;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
