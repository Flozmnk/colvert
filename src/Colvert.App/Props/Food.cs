using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Shapes;
using Colvert.App.Win32;
using Colvert.Core.Physics;
using Colvert.Core.Vitals;

namespace Colvert.App.Props;

/// <summary>Un aliment qui tombe près de Colvert : pomme, cookie ou part de gâteau, dessinés à la main en vectoriel.</summary>
public sealed class FoodProp : PropWindow
{
    public static readonly PhysicsParams Physics = new(HalfWidth: 20, Height: 40);

    public FoodProp(FoodKind kind) : base(36)
    {
        Kind = kind;
        Content = kind switch
        {
            FoodKind.Cookie => Cookie(),
            FoodKind.Cake => Cake(),
            _ => Apple(),
        };
        Cursor = Cursors.Hand;
        // Dans la main de Flo : clic gauche = la lâcher, clic droit = la reprendre.
        MouseLeftButtonUp += (_, e) => { e.Handled = true; if (InHand) Release(); };
        MouseRightButtonUp += (_, e) => { e.Handled = true; Cancelled?.Invoke(); };
    }

    public FoodKind Kind { get; }
    public bool Landed { get; set; }

    /// <summary>Flo la tient au bout de la souris, au-dessus de Colvert.</summary>
    public bool InHand { get; private set; }

    public double InHandSeconds { get; private set; }

    public event Action? Cancelled;

    public void TakeInHand()
    {
        InHand = true;
        InHandSeconds = 0;
        Body.Held = true;
        Body.Drop();
        FollowCursor(0);
    }

    /// <summary>Suit la souris : le curseur tient la friandise par le haut.</summary>
    public void FollowCursor(double dt)
    {
        if (!InHand) return;
        InHandSeconds += dt;
        var (x, y) = SystemState.CursorPos();
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        Body.X = x;
        Body.Y = y + 30 * dpi;
        Place();
    }

    public void Release()
    {
        if (!InHand) return;
        InHand = false;
        Body.Held = false;
        Body.Vx = 0;
        Body.Vy = 0;
        Body.Drop();
    }

    private static Canvas NewCanvas() => new() { Width = 36, Height = 36 };

    private static UIElement At(UIElement e, double left, double top)
    {
        Canvas.SetLeft(e, left);
        Canvas.SetTop(e, top);
        return e;
    }

    private static Canvas Apple()
    {
        var c = NewCanvas();
        c.Children.Add(At(new Rectangle { Width = 3, Height = 8, Fill = Brush("#7A4E2D"), RadiusX = 1.5, RadiusY = 1.5 }, 16.5, 4));
        c.Children.Add(At(new Ellipse
        {
            Width = 10, Height = 6, Fill = Brush("#7CC36E"),
            RenderTransform = new RotateTransform(-25, 5, 3),
        }, 19, 4));
        c.Children.Add(At(new Ellipse { Width = 26, Height = 24, Fill = Brush("#F25C54"), Stroke = Brush("#C8423C"), StrokeThickness = 1.2 }, 5, 11));
        c.Children.Add(At(new Ellipse { Width = 7, Height = 5, Fill = Brush("#FFFFFF"), Opacity = 0.55 }, 10, 15));
        return c;
    }

    private static Canvas Cookie()
    {
        var c = NewCanvas();
        c.Children.Add(At(new Ellipse { Width = 30, Height = 26, Fill = Brush("#E0A866"), Stroke = Brush("#B97F43"), StrokeThickness = 1.2 }, 3, 9));
        foreach (var (x, y) in new[] { (10.0, 15.0), (19.0, 13.0), (23.0, 21.0), (13.0, 24.0), (8.0, 20.0) })
            c.Children.Add(At(new Ellipse { Width = 4, Height = 3.5, Fill = Brush("#6B4226") }, x, y));
        return c;
    }

    private static Canvas Cake()
    {
        var c = NewCanvas();
        c.Children.Add(new Polygon
        {
            Points = new PointCollection { new(4, 34), new(32, 34), new(32, 18), new(4, 26) },
            Fill = Brush("#F6DDA8"), Stroke = Brush("#D9B26F"), StrokeThickness = 1,
        });
        c.Children.Add(new Polygon
        {
            Points = new PointCollection { new(4, 26), new(32, 18), new(32, 13), new(4, 21) },
            Fill = Brush("#FFF6F0"), Stroke = Brush("#F2C9D2"), StrokeThickness = 1,
        });
        c.Children.Add(new Rectangle { Width = 28, Height = 2.5, Fill = Brush("#F7A8B8") }.Also(r => { Canvas.SetLeft(r, 4); Canvas.SetTop(r, 27); r.RenderTransform = new SkewTransform(0, -15); }));
        c.Children.Add(At(new Ellipse { Width = 8, Height = 8, Fill = Brush("#E2364B") }, 20, 6));
        c.Children.Add(At(new Ellipse { Width = 2.5, Height = 2, Fill = Brush("#FFFFFF"), Opacity = 0.7 }, 22, 7.5));
        return c;
    }
}

internal static class FluentExtensions
{
    public static T Also<T>(this T value, Action<T> apply)
    {
        apply(value);
        return value;
    }
}
