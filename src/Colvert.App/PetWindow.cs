using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Colvert.App.Skins;
using Colvert.App.Win32;
using Colvert.Core.Animation;
using Colvert.Core.Behavior;

namespace Colvert.App;

/// <summary>
/// La petite fenêtre transparente où vit Colvert. Elle ne prend jamais le focus, n'apparaît ni dans
/// la barre des tâches ni dans Alt+Tab, et se place en pixels physiques (les pieds de Colvert = un point).
/// </summary>
public sealed class PetWindow : Window
{
    public const double DisplayHeight = 110;   // DIP, pour l'image de référence (vue de face)
    private const double BoxWidth = 180, BoxHeight = 170, FootMargin = 6;
    private const double DragThreshold = 6;    // DIP

    private readonly Skin _skin;
    private readonly Image _image = new();
    private readonly ScaleTransform _scale = new();
    private readonly RotateTransform _rotate = new();
    private readonly TranslateTransform _translate = new();

    private Pose? _currentPose;
    private BitmapSource? _currentFrame;
    private int _lastLeft = int.MinValue, _lastTop = int.MinValue;
    private bool _pressed, _dragging;
    private (int x, int y) _pressPoint;

    public event Action? Grabbed;
    public event Action? Released;
    public event Action? Clicked;
    public event Action? RightClicked;

    public PetWindow(Skin skin)
    {
        _skin = skin;
        Title = "Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        Width = BoxWidth;
        Height = BoxHeight;
        Left = -10000;
        Top = -10000;

        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        var group = new TransformGroup();
        group.Children.Add(_scale);
        group.Children.Add(_rotate);
        group.Children.Add(_translate);
        _image.RenderTransform = group;

        var canvas = new Canvas { Width = BoxWidth, Height = BoxHeight };
        canvas.Children.Add(_image);
        Content = canvas;

        SourceInitialized += (_, _) =>
            Native.AddExStyle(Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);

        MouseLeftButtonDown += OnLeftDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnLeftUp;
        MouseRightButtonUp += (_, e) => { e.Handled = true; RightClicked?.Invoke(); };
        LostMouseCapture += (_, _) => EndDrag(released: true);
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    public bool IsDragging => _dragging;

    private double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>Place la fenêtre pour que les pieds de Colvert soient au point (feetX, feetY), en pixels physiques.</summary>
    public void Place(double feetX, double feetY)
    {
        double dpi = DpiScale;
        int left = (int)Math.Round(feetX - BoxWidth * dpi / 2);
        int top = (int)Math.Round(feetY - (BoxHeight - FootMargin) * dpi);
        if (left == _lastLeft && top == _lastTop) return;
        _lastLeft = left;
        _lastTop = top;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, left, top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    /// <summary>Repasse au premier plan (d'autres fenêtres « toujours visibles » peuvent passer devant).</summary>
    public void EnsureTopmost() =>
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);

    public void Render(Pose pose, AnimTransform anim, int facing, double t)
    {
        var sp = _skin.Get(pose);
        var frame = sp.Frames[sp.Frames.Count == 1 ? 0 : (int)(t * 8) % sp.Frames.Count];

        if (pose != _currentPose || !ReferenceEquals(frame, _currentFrame))
        {
            _currentPose = pose;
            _currentFrame = frame;
            double k = DisplayHeight / _skin.ReferenceHeight * sp.Scale;
            double w = frame.PixelWidth * k, h = frame.PixelHeight * k;
            _image.Source = frame;
            _image.Width = w;
            _image.Height = h;
            Canvas.SetLeft(_image, (BoxWidth - w) / 2);
            Canvas.SetTop(_image, BoxHeight - FootMargin - sp.FootY * h);
            _image.RenderTransformOrigin = new Point(0.5, sp.FootY);
        }

        bool mirror = facing > 0 && _skin.ProfileFacesLeft
                      && pose is Pose.Profile or Pose.ThreeQuarter or Pose.Walk;
        _scale.ScaleX = anim.ScaleX * (mirror ? -1 : 1);
        _scale.ScaleY = anim.ScaleY;
        _rotate.Angle = anim.RotationDeg;
        _translate.Y = anim.OffsetY;
    }

    private void OnLeftDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _pressed = true;
        _dragging = false;
        _pressPoint = SystemState.CursorPos();
        CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_pressed || _dragging) return;
        var (x, y) = SystemState.CursorPos();
        double threshold = DragThreshold * DpiScale;
        double dx = x - _pressPoint.x, dy = y - _pressPoint.y;
        if (dx * dx + dy * dy >= threshold * threshold)
        {
            _dragging = true;
            Grabbed?.Invoke();
        }
    }

    private void OnLeftUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        bool wasDragging = _dragging;
        bool wasPressed = _pressed;
        _pressed = false;
        _dragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (wasDragging) Released?.Invoke();
        else if (wasPressed) Clicked?.Invoke();
    }

    private void EndDrag(bool released)
    {
        if (!_dragging) { _pressed = false; return; }
        _pressed = false;
        _dragging = false;
        if (released) Released?.Invoke();
    }
}
