using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Colvert.App.Speech;
using Colvert.App.Win32;

namespace Colvert.App;

/// <summary>Une lettre de Colvert, sur papier crème ligné. Elle ne prend pas le clavier ; un clic la referme.</summary>
public sealed class LetterWindow : Window
{
    public LetterWindow(string text)
    {
        Title = "Une lettre de Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var lines = new DrawingBrush
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 10, 28),
            ViewportUnits = BrushMappingMode.Absolute,
            Drawing = new GeometryDrawing(BubbleStyle.Make("#FFFBF0"), new Pen(BubbleStyle.Make("#EEDFC4"), 1),
                new RectangleGeometry(new Rect(0, 0, 10, 28))),
        };

        var body = new TextBlock
        {
            Text = text,
            FontFamily = new FontFamily("Segoe Print, Segoe UI"),
            FontSize = 15,
            Foreground = BubbleStyle.Text,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 28,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Width = 340,
        };
        var hint = new TextBlock
        {
            Text = "(clique pour ranger la lettre)",
            FontFamily = BubbleStyle.Font,
            FontSize = 11,
            Foreground = BubbleStyle.TextSoft,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0),
        };
        var panel = new StackPanel();
        panel.Children.Add(body);
        panel.Children.Add(hint);

        var paper = new Border
        {
            Background = lines,
            BorderBrush = BubbleStyle.Make("#E6D3B0"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(30, 26, 30, 18),
            Child = panel,
            Effect = BubbleStyle.Shadow(),
            RenderTransform = new RotateTransform(-1.2),
        };
        var stamp = new Border
        {
            Width = 34,
            Height = 40,
            Background = BubbleStyle.Make("#8FD3C1"),
            BorderBrush = BubbleStyle.White,
            BorderThickness = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 10, 14, 0),
            RenderTransform = new RotateTransform(6),
            Child = new TextBlock { Text = "♥", FontSize = 16, Foreground = BubbleStyle.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var layer = new Grid();
        layer.Children.Add(paper);
        layer.Children.Add(stamp);
        Content = new Border { Padding = new Thickness(20), Child = layer };

        SourceInitialized += (_, _) =>
            Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        MouseLeftButtonUp += (_, e) => { e.Handled = true; Close(); };
        Cursor = Cursors.Hand;
    }
}
