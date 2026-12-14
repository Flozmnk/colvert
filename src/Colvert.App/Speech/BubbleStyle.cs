using System.Windows;
using System.Windows.Media;

namespace Colvert.App.Speech;

/// <summary>Couleurs et police communes aux bulles et aux petites fenêtres de Colvert : clair, doux, arrondi.</summary>
internal static class BubbleStyle
{
    public static readonly SolidColorBrush Cream = Make("#FFF8E7");
    public static readonly SolidColorBrush CreamBorder = Make("#EADFC8");
    public static readonly SolidColorBrush Text = Make("#5A4632");
    public static readonly SolidColorBrush TextSoft = Make("#9A8B78");
    public static readonly SolidColorBrush Tag = Make("#F4A259");
    public static readonly SolidColorBrush White = Make("#FFFFFF");
    public static readonly FontFamily Font = new("Segoe UI Rounded, Segoe UI Variable Text, Segoe UI");

    public static SolidColorBrush Make(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    public static System.Windows.Media.Effects.DropShadowEffect Shadow() => new()
    {
        BlurRadius = 14,
        ShadowDepth = 2,
        Direction = 270,
        Opacity = 0.16,
        Color = Color.FromRgb(0x5A, 0x46, 0x32),
    };

    /// <summary>La pastille orangée « Colvert », légèrement penchée.</summary>
    public static FrameworkElement NameTag()
    {
        var tag = new System.Windows.Controls.Border
        {
            Background = Tag,
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(10, 2, 10, 3),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4, 0, 0, 0),
            RenderTransform = new RotateTransform(-4),
            Child = new System.Windows.Controls.TextBlock
            {
                Text = "Colvert",
                Foreground = White,
                FontFamily = Font,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
            },
        };
        return tag;
    }
}
