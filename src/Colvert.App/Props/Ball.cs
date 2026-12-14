using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Colvert.App.Win32;
using Colvert.Core.Interaction;
using Colvert.Core.Physics;
using Colvert.Core.World;

namespace Colvert.App.Props;

/// <summary>La balle : elle rebondit, roule, et Flo peut l'attraper et la lancer. Clic droit = la ranger.</summary>
public sealed class BallProp : PropWindow
{
    public static readonly PhysicsParams Physics = new(Restitution: 0.6, GroundFriction: 0.8, AirDrag: 0.2, HalfWidth: 16, Height: 32, MinBounce: 120);
    private const double MaxThrowSpeed = 3000;

    private readonly RotateTransform _spin = new(0, 16, 16);
    private readonly CursorTracker _tracker = new();
    private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    private (double dx, double dy) _grab;
    private bool _pressed;

    public BallProp() : base(32)
    {
        var c = new Canvas { Width = 32, Height = 32, RenderTransform = _spin };
        c.Children.Add(new Ellipse { Width = 30, Height = 30, Fill = Brush("#FF8A7A"), Margin = new System.Windows.Thickness(1) });
        c.Children.Add(new Path
        {
            Data = Geometry.Parse("M 3,13 C 10,9 22,9 29,13 L 29,19 C 22,15 10,15 3,19 Z"),
            Fill = Brush("#FFFFFF"),
        });
        c.Children.Add(new Ellipse { Width = 30, Height = 30, Stroke = Brush("#D9604F"), StrokeThickness = 1.5, Margin = new System.Windows.Thickness(1) });
        var shine = new Ellipse { Width = 7, Height = 5, Fill = Brush("#FFFFFF"), Opacity = 0.6 };
        Canvas.SetLeft(shine, 8);
        Canvas.SetTop(shine, 6);
        c.Children.Add(shine);
        Content = c;
        Cursor = Cursors.Hand;

        MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            var (x, y) = SystemState.CursorPos();
            _grab = (Body.X - x, Body.Y - y);
            _pressed = true;
            InHand = false;
            Carried = false;
            Body.Held = true;
            Body.Drop();
            CaptureMouse();
        };
        MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (InHand && !_pressed) { _pressed = true; InHand = false; }   // un simple clic la lance aussi
            Throw();
        };
        LostMouseCapture += (_, _) => Throw();
        MouseRightButtonUp += (_, e) => { e.Handled = true; RightClicked?.Invoke(); };
    }

    public event Action? RightClicked;

    /// <summary>Flo vient de la lancer : Colvert peut aller la chercher.</summary>
    public event Action? Thrown;

    /// <summary>Colvert la tient dans son bec : il la rapporte.</summary>
    public bool Carried { get; set; }

    /// <summary>La balle apparaît dans la main de Flo : elle suit la souris jusqu'au lancer.</summary>
    public void StartInHand()
    {
        var (x, y) = SystemState.CursorPos();
        double dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
        _grab = (0, 16 * dpi);
        Body.X = x;
        Body.Y = y + 16 * dpi;
        Body.Held = true;
        Body.Drop();
        _pressed = false;
        InHand = true;
    }

    /// <summary>Elle suit la souris sans qu'on appuie (juste après l'avoir sortie du menu).</summary>
    public bool InHand { get; private set; }

    /// <summary>Secondes depuis le dernier coup de patte ou lancer.</summary>
    public double IdleSeconds { get; private set; }

    public void Kick(double vx, double vy)
    {
        Body.Vx = vx;
        Body.Vy = vy;
        Body.Drop();
        IdleSeconds = 0;
    }

    public void Tick(double dt, IReadOnlyList<Platform> platforms, IReadOnlyList<MonitorInfo> monitors)
    {
        IdleSeconds += dt;
        var (cx, cy) = SystemState.CursorPos();
        _tracker.Update(cx, cy, _clock.Elapsed.TotalSeconds, new RectD(0, 0, 0, 0), 1);
        if (Carried)
        {
            IdleSeconds = 0;
        }
        else if (Body.Held)
        {
            Body.X = cx + _grab.dx;
            Body.Y = cy + _grab.dy;
            IdleSeconds = 0;
        }
        else
        {
            PhysicsEngine.Step(Body, platforms, monitors, Physics, dt);
            _spin.Angle += Body.Vx * dt * 3.5;
        }
        Place();
    }

    private void Throw()
    {
        if (!_pressed) return;
        _pressed = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        Body.Held = false;
        var (vx, vy) = _tracker.Velocity;
        double speed = Math.Sqrt(vx * vx + vy * vy);
        if (speed > MaxThrowSpeed) { vx *= MaxThrowSpeed / speed; vy *= MaxThrowSpeed / speed; }
        Kick(vx, vy);
        Thrown?.Invoke();
    }
}
