using System.Runtime.InteropServices;
using Colvert.Core.Geometry;
using Colvert.Core.World;

namespace Colvert.App.Win32;

/// <summary>Prend la photo du bureau : fenêtres visibles (de la plus haute à la plus basse) et écrans.</summary>
public sealed class WindowSensor
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow",
    };

    private readonly Func<IReadOnlyCollection<IntPtr>> _ownWindows;

    public WindowSensor(Func<IReadOnlyCollection<IntPtr>> ownWindows)
    {
        _ownWindows = ownWindows;
    }

    public WorldSnapshot Capture()
    {
        var own = new HashSet<IntPtr>(_ownWindows());
        var windows = new List<WindowInfo>();
        Native.EnumWindows((h, _) =>
        {
            if (!own.Contains(h) && IsCandidate(h) && TryGetBounds(h, out var r))
                windows.Add(new WindowInfo(h.ToInt64(), r));
            return true;
        }, IntPtr.Zero);
        return new WorldSnapshot(windows, CaptureMonitors());
    }

    private static bool IsCandidate(IntPtr h)
    {
        if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
        if (Native.GetWindowTextLength(h) == 0) return false;
        long ex = Native.GetWindowLongPtr(h, Native.GWL_EXSTYLE).ToInt64();
        if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return false;
        if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;
        return !ShellClasses.Contains(Native.ClassName(h));
    }

    internal static bool TryGetBounds(IntPtr h, out RectI bounds)
    {
        Native.RECT r;
        if (Native.DwmGetWindowAttribute(h, Native.DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<Native.RECT>()) != 0
            && !Native.GetWindowRect(h, out r))
        {
            bounds = default;
            return false;
        }
        bounds = new RectI(r.Left, r.Top, r.Right, r.Bottom);
        return bounds.Width > 0 && bounds.Height > 0;
    }

    public static IReadOnlyList<MonitorInfo> CaptureMonitors()
    {
        var raw = new List<(RectI bounds, RectI work, double scale, bool primary)>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref Native.RECT rect, IntPtr data) =>
        {
            var info = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
            if (Native.GetMonitorInfo(hMon, ref info))
            {
                double scale = 1;
                if (Native.GetDpiForMonitor(hMon, Native.MDT_EFFECTIVE_DPI, out uint dpi, out _) == 0 && dpi > 0)
                    scale = dpi / 96.0;
                raw.Add((ToRect(info.rcMonitor), ToRect(info.rcWork), scale, (info.dwFlags & Native.MONITORINFOF_PRIMARY) != 0));
            }
            return true;
        }, IntPtr.Zero);

        return raw
            .OrderByDescending(m => m.primary)
            .ThenBy(m => m.bounds.Left)
            .Select((m, i) => new MonitorInfo(i, m.bounds, m.work, m.scale))
            .ToList();
    }

    private static RectI ToRect(Native.RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);
}
