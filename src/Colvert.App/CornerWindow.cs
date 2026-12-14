using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Colvert.App.Speech;
using Colvert.App.Win32;
using Colvert.Core.Geometry;
using Colvert.Core.World;

namespace Colvert.App;

/// <summary>Le coin : deux petits murs en bois clair et une pancarte. On y dépose Colvert pour le punir.</summary>
public sealed class CornerWindow : Window
{
    public const long PlatformId = -1000;
    public const double BoxWidth = 120, BoxHeight = 96;
    private const double FloorInset = 10;

    public CornerWindow()
    {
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

        var wood = BubbleStyle.Make("#E9CFA3");
        var woodDark = BubbleStyle.Make("#C9A675");
        var c = new Canvas { Width = BoxWidth, Height = BoxHeight };

        // Sol, mur du fond, mur de droite (vue de trois quarts).
        c.Children.Add(new Polygon
        {
            Points = new PointCollection { new(8, 86), new(112, 86), new(100, 74), new(20, 74) },
            Fill = BubbleStyle.Make("#F3E4C8"), Stroke = woodDark, StrokeThickness = 1.2,
        });
        c.Children.Add(new Polygon
        {
            Points = new PointCollection { new(20, 74), new(100, 74), new(100, 14), new(20, 14) },
            Fill = wood, Stroke = woodDark, StrokeThickness = 1.2,
        });
        c.Children.Add(new Polygon
        {
            Points = new PointCollection { new(100, 14), new(112, 4), new(112, 86), new(100, 74) },
            Fill = BubbleStyle.Make("#DDBE8C"), Stroke = woodDark, StrokeThickness = 1.2,
        });
        for (int i = 1; i < 4; i++)
            c.Children.Add(new Line { X1 = 20, X2 = 100, Y1 = 14 + i * 15, Y2 = 14 + i * 15, Stroke = woodDark, StrokeThickness = 0.6, Opacity = 0.5 });

        var sign = new Border
        {
            Background = BubbleStyle.Cream,
            BorderBrush = woodDark,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 1, 6, 2),
            RenderTransform = new RotateTransform(-6),
            Child = new TextBlock { Text = "au coin", FontFamily = BubbleStyle.Font, FontSize = 11, Foreground = BubbleStyle.Text },
        };
        Canvas.SetLeft(sign, 30);
        Canvas.SetTop(sign, 20);
        c.Children.Add(sign);

        Content = new Grid { Children = { c }, Effect = BubbleStyle.Shadow() };
        SourceInitialized += (_, _) =>
            Native.AddExStyle(Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Rectangle occupé, en pixels physiques.</summary>
    public RectI Bounds { get; private set; }

    /// <summary>Place le coin en bas à droite de la zone de travail de l'écran.</summary>
    public void PlaceOn(MonitorInfo m)
    {
        double s = m.Scale;
        int w = (int)Math.Round(BoxWidth * s), h = (int)Math.Round(BoxHeight * s);
        int left = m.WorkArea.Right - w - (int)(24 * s);
        int top = m.WorkArea.Bottom - h - (int)(4 * s);
        Bounds = new RectI(left, top, left + w, top + h);
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, left, top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    public double CenterX => (Bounds.Left + Bounds.Right) / 2.0;

    /// <summary>Le sol du coin, sur lequel Colvert se tient pendant sa punition.</summary>
    public Platform Floor(double scale)
    {
        int y = (int)Math.Round(Bounds.Bottom - FloorInset * scale);
        int inset = (int)Math.Round(20 * scale);
        return new Platform(PlatformId, PlatformKind.WindowTop, y, Bounds.Left + inset, Bounds.Right - inset, Bounds.Left);
    }
}
