using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Colvert.App.Win32;
using Colvert.Core.Physics;

namespace Colvert.App.Props;

/// <summary>Petite fenêtre transparente pour un objet du monde (aliment, balle). Le point (X, Y) du corps est son bas-centre.</summary>
public abstract class PropWindow : Window
{
    private int _lastLeft = int.MinValue, _lastTop = int.MinValue;

    protected PropWindow(double size)
    {
        Size = size;
        Title = "Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Width = size;
        Height = size;
        Left = -10000;
        Top = -10000;
        SourceInitialized += (_, _) =>
            Native.AddExStyle(Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    public double Size { get; }
    public Body Body { get; } = new();
    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    public void Place()
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        int left = (int)Math.Round(Body.X - Size * dpi / 2);
        int top = (int)Math.Round(Body.Y - (Size - 1) * dpi);
        if (left == _lastLeft && top == _lastTop) return;
        _lastLeft = left;
        _lastTop = top;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, left, top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    protected static SolidColorBrush Brush(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}
