using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Colvert.App.Props;
using Colvert.App.Speech;
using Colvert.Core.Animation;

namespace Colvert.App;

/// <summary>
/// Dessine les emotes animées (étoiles, notes, cœurs, Zzz…) autour de la tête de Colvert.
/// Toutes les formes sont dessinées ici en vectoriel : ce sont des dessins originaux.
/// </summary>
public sealed class EmoteLayer
{
    private readonly Dictionary<(Glyph glyph, int slot), FrameworkElement> _pool = new();
    private readonly HashSet<FrameworkElement> _visible = new();

    public Canvas Root { get; } = new() { IsHitTestVisible = false };

    public void Render(EmoteKind kind, double t, double anchorX, double anchorY)
    {
        var used = new HashSet<FrameworkElement>();
        foreach (var p in EmoteAnimator.Particles(kind, t))
        {
            var key = (p.Glyph, p.Slot);
            if (!_pool.TryGetValue(key, out var el))
            {
                el = Create(p.Glyph);
                _pool[key] = el;
                Root.Children.Add(el);
            }
            var group = (TransformGroup)el.RenderTransform;
            var scale = (ScaleTransform)group.Children[0];
            var rotate = (RotateTransform)group.Children[1];
            scale.ScaleX = scale.ScaleY = p.Scale;
            rotate.Angle = p.Rotation;
            Canvas.SetLeft(el, anchorX + p.X - el.Width / 2);
            Canvas.SetTop(el, anchorY + p.Y - el.Height / 2);
            el.Opacity = p.Opacity;
            el.Visibility = Visibility.Visible;
            used.Add(el);
        }
        foreach (var el in _visible)
            if (!used.Contains(el)) el.Visibility = Visibility.Hidden;
        _visible.Clear();
        _visible.UnionWith(used);
    }

    private static FrameworkElement Create(Glyph glyph)
    {
        FrameworkElement el = glyph switch
        {
            Glyph.Star => PathOf("M 0,-10 C 1.6,-2 2,-1.6 10,0 C 2,1.6 1.6,2 0,10 C -1.6,2 -2,1.6 -10,0 C -2,-1.6 -1.6,-2 0,-10 Z",
                "#FFD54A", "#F2B233"),
            Glyph.Note => PathOf("M 2,-11 L 4,-11 L 4,5 C 4,8.5 -1,10 -3.5,8.5 C -6,7 -5,3.5 -1.5,3 C 0,2.8 1.3,3 2,3.4 Z " +
                                  "M 4,-11 C 8,-9 10,-6 9,-2 C 8,-5 6,-6 4,-6.5 Z", "#F4A259", "#D9823A"),
            Glyph.Heart => PathOf("M 0,9 C -12,1 -10,-9 -3,-7 C -1.5,-6.5 -0.5,-5.3 0,-4 C 0.5,-5.3 1.5,-6.5 3,-7 C 10,-9 12,1 0,9 Z",
                "#F7A1B5", "#E57891"),
            Glyph.Vein => StrokeOf("M -8,-2 Q -3,-3 -2,-8 M 2,-8 Q 3,-3 8,-2 M 8,2 Q 3,3 2,8 M -2,8 Q -3,3 -8,2", "#E2364B", 2.6),
            Glyph.Puff => PathOf("M -10,4 C -14,4 -14,-3 -9,-3 C -9,-8 -2,-9 0,-5 C 2,-10 10,-8 9,-2 C 14,-2 14,5 9,5 Z",
                "#FFFFFF", "#CFC6B8"),
            Glyph.Drop => PathOf("M 0,-8 C 3,-3 6,1 6,3.5 C 6,7 3,9 0,9 C -3,9 -6,7 -6,3.5 C -6,1 -3,-3 0,-8 Z", "#A9D8F5", "#6FB3E0"),
            Glyph.Swirl => StrokeOf("M 0,0 C 3,-1 4,3 1,5 C -3,7 -7,3 -6,-1 C -5,-7 3,-9 7,-4 C 10,0 9,6 5,9", "#A78BD6", 2.2),
            Glyph.Exclaim => PathOf("M -2.8,-12 L 2.8,-12 L 1.6,4 L -1.6,4 Z M 0,6.5 A 2.4,2.4 0 1 1 -0.01,6.5 Z", "#FFC93C", "#D99A1E"),
            Glyph.Burst => StrokeOf("M -9,-6 L -3,-2 M -10,2 L -4,2 M -8,9 L -3,5", "#F2B233", 2.2),
            Glyph.Flower => Flower(),
            Glyph.Question => TextOf("?", "#8E7CC3", 24),
            Glyph.Z => TextOf("Z", "#8EA6D8", 18),
            _ => new Canvas(),
        };
        var group = new TransformGroup();
        group.Children.Add(new ScaleTransform());
        group.Children.Add(new RotateTransform());
        el.RenderTransform = group;
        el.RenderTransformOrigin = new Point(0.5, 0.5);
        el.IsHitTestVisible = false;
        return el;
    }

    private static FrameworkElement Wrap(FrameworkElement shape, double size = 28)
    {
        var host = new Grid { Width = size, Height = size };
        shape.HorizontalAlignment = HorizontalAlignment.Center;
        shape.VerticalAlignment = VerticalAlignment.Center;
        host.Children.Add(shape);
        return host;
    }

    private static FrameworkElement PathOf(string data, string fill, string stroke) => Wrap(new Path
    {
        Data = Geometry.Parse(data),
        Fill = BubbleStyle.Make(fill),
        Stroke = BubbleStyle.Make(stroke),
        StrokeThickness = 1.2,
        StrokeLineJoin = PenLineJoin.Round,
        Stretch = Stretch.None,
        Width = 28,
        Height = 28,
    }.Also(CenterGeometry));

    private static FrameworkElement StrokeOf(string data, string stroke, double thickness) => Wrap(new Path
    {
        Data = Geometry.Parse(data),
        Stroke = BubbleStyle.Make(stroke),
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        Stretch = Stretch.None,
        Width = 28,
        Height = 28,
    }.Also(CenterGeometry));

    /// <summary>Les tracés sont dessinés autour de (0, 0) : on les recentre dans leur boîte de 28×28.</summary>
    private static void CenterGeometry(Path p)
    {
        var g = p.Data.Clone();
        g.Transform = new TranslateTransform(14, 14);
        p.Data = g;
    }

    private static FrameworkElement TextOf(string text, string color, double size) => Wrap(new TextBlock
    {
        Text = text,
        FontFamily = BubbleStyle.Font,
        FontWeight = FontWeights.Bold,
        FontSize = size,
        Foreground = BubbleStyle.Make(color),
    });

    private static FrameworkElement Flower()
    {
        var c = new Canvas { Width = 28, Height = 28 };
        var petal = BubbleStyle.Make("#F9BBD0");
        for (int i = 0; i < 5; i++)
        {
            var e = new Ellipse { Width = 9, Height = 9, Fill = petal };
            double a = i * 2 * Math.PI / 5 - Math.PI / 2;
            Canvas.SetLeft(e, 14 + 5.5 * Math.Cos(a) - 4.5);
            Canvas.SetTop(e, 14 + 5.5 * Math.Sin(a) - 4.5);
            c.Children.Add(e);
        }
        var heart = new Ellipse { Width = 6, Height = 6, Fill = BubbleStyle.Make("#FFE08A") };
        Canvas.SetLeft(heart, 11);
        Canvas.SetTop(heart, 11);
        c.Children.Add(heart);
        return Wrap(c);
    }
}
