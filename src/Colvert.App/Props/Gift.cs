using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Colvert.Core.Physics;

namespace Colvert.App.Props;

/// <summary>Un petit paquet cadeau posé par Colvert. Un clic l'ouvre.</summary>
public sealed class GiftProp : PropWindow
{
    public static readonly PhysicsParams Physics = new(HalfWidth: 20, Height: 40);

    public GiftProp() : base(38)
    {
        var c = new Canvas { Width = 38, Height = 38, Cursor = Cursors.Hand };
        c.Children.Add(Shape(new Rectangle { Width = 28, Height = 20, RadiusX = 3, RadiusY = 3, Fill = Brush("#8FD3C1"), Stroke = Brush("#5FAE99"), StrokeThickness = 1.2 }, 5, 16));
        c.Children.Add(Shape(new Rectangle { Width = 32, Height = 7, RadiusX = 2, RadiusY = 2, Fill = Brush("#A6E0D0"), Stroke = Brush("#5FAE99"), StrokeThickness = 1.2 }, 3, 11));
        c.Children.Add(Shape(new Rectangle { Width = 6, Height = 27, Fill = Brush("#F28AA0") }, 16, 10));
        c.Children.Add(new Path
        {
            Data = Geometry.Parse("M 19,11 C 13,2 6,6 12,10 Z M 19,11 C 25,2 32,6 26,10 Z"),
            Fill = Brush("#F7A1B5"),
            Stroke = Brush("#E57891"),
            StrokeThickness = 1,
        });
        Content = c;
        MouseLeftButtonUp += (_, e) => { e.Handled = true; Opened?.Invoke(); };
    }

    public event Action? Opened;
    public bool Landed { get; set; }

    private static Shape Shape(Shape s, double left, double top)
    {
        Canvas.SetLeft(s, left);
        Canvas.SetTop(s, top);
        return s;
    }
}
