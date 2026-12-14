using System.Windows.Interop;
using Colvert.App.Win32;

namespace Colvert.App.Shell;

/// <summary>Raccourci clavier global Ctrl+Alt+C (Ne pas déranger).</summary>
public sealed class Hotkey : IDisposable
{
    private const int Id = 0xC01;
    private const uint VK_C = 0x43;
    private readonly HwndSource _source;
    private bool _registered;

    public Hotkey()
    {
        _source = new HwndSource(new HwndSourceParameters("ColvertHotkey") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(WndProc);
    }

    public event Action? Pressed;

    /// <summary>Faux si le raccourci est déjà pris par une autre appli (le menu marche quand même).</summary>
    public bool Register()
    {
        _registered = Native.RegisterHotKey(_source.Handle, Id, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, VK_C);
        return _registered;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && wParam.ToInt32() == Id)
        {
            handled = true;
            Pressed?.Invoke();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_registered) Native.UnregisterHotKey(_source.Handle, Id);
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }
}
