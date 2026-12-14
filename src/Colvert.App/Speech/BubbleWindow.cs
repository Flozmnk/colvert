using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Colvert.App.Win32;
using Colvert.Core.Geometry;
using Colvert.Core.Voice;

namespace Colvert.App.Speech;

/// <summary>
/// La bulle au-dessus de la tête de Colvert. Elle ne prend jamais le focus. Le texte s'écrit
/// lettre par lettre au rythme du babillage ; un clic termine l'écriture, un second clic ferme la bulle.
/// </summary>
public sealed class BubbleWindow : Window
{
    private const double LingerBase = 2.5, LingerPerChar = 0.05, LingerBetweenBubbles = 1.2;

    private readonly string _text;
    private readonly IReadOnlyList<Syllable> _plan;
    private readonly Run _shown = new();
    private readonly Run _hidden = new();
    private readonly TextBlock _more;
    private readonly double _revealEnd;
    private readonly double _linger;
    private double? _startedAt;
    private int _revealed = -1;
    private bool _forcedComplete;
    private double _completedAt = double.NaN;

    public event Action? SkipRequested;

    public BubbleWindow(string text, IReadOnlyList<Syllable> plan, bool moreToCome)
    {
        _text = text;
        _plan = plan;
        _revealEnd = plan.Count == 0 ? 0 : plan[^1].Start + plan[^1].Duration;
        _linger = moreToCome ? LingerBetweenBubbles : LingerBase + LingerPerChar * text.Length;

        Title = "Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        Left = -10000;
        Top = -10000;

        _hidden.Foreground = Brushes.Transparent;
        var body = new TextBlock
        {
            FontFamily = BubbleStyle.Font,
            FontSize = 15,
            Foreground = BubbleStyle.Text,
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 21,
            MaxWidth = 280,
        };
        body.Inlines.Add(_shown);
        body.Inlines.Add(_hidden);
        _hidden.Text = text;

        _more = new TextBlock
        {
            Text = "▾",
            FontSize = 12,
            Foreground = BubbleStyle.Tag,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, -2, -4, -6),
            Visibility = Visibility.Hidden,
        };

        var content = new StackPanel();
        content.Children.Add(body);
        if (moreToCome) content.Children.Add(_more);

        var bubble = new Border
        {
            Background = BubbleStyle.Cream,
            BorderBrush = BubbleStyle.CreamBorder,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(22),
            Padding = new Thickness(18, 16, 18, 12),
            Margin = new Thickness(0, 12, 0, 0),
            MinWidth = 120,
            Child = content,
        };

        var tail = new Path
        {
            Data = Geometry.Parse("M 0,0 L 18,0 L 9,12 Z"),
            Fill = BubbleStyle.Cream,
            Stroke = BubbleStyle.CreamBorder,
            StrokeThickness = 1.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, -2, 0, 0),
        };
        // Cache le trait de bordure entre la bulle et la queue.
        var seam = new Rectangle
        {
            Width = 15,
            Height = 3,
            Fill = BubbleStyle.Cream,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, -1.5),
        };

        var stack = new Grid();
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        stack.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var bubbleLayer = new Grid();
        bubbleLayer.Children.Add(bubble);
        bubbleLayer.Children.Add(seam);
        bubbleLayer.Children.Add(BubbleStyle.NameTag());
        Grid.SetRow(bubbleLayer, 0);
        Grid.SetRow(tail, 1);
        stack.Children.Add(bubbleLayer);
        stack.Children.Add(tail);

        Content = new Border
        {
            Padding = new Thickness(14, 6, 14, 14),
            Child = new Grid { Children = { stack }, Effect = BubbleStyle.Shadow() },
        };

        SourceInitialized += (_, _) =>
            Native.AddExStyle(new WindowInteropHelper(this).Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
        MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            SkipRequested?.Invoke();
        };
    }

    public bool IsComplete { get; private set; }
    public bool IsFinished { get; private set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Démarre l'écriture (au moment où la voix commence).</summary>
    public void Start(double now) => _startedAt = now;

    /// <summary>Clic : termine l'écriture, ou ferme la bulle si tout est écrit.</summary>
    public void Skip(double now)
    {
        if (!IsComplete)
        {
            _forcedComplete = true;
            Update(now);
        }
        else
        {
            IsFinished = true;
        }
    }

    public void Update(double now)
    {
        if (IsFinished) return;
        if (_startedAt is not { } start) return;
        double elapsed = now - start;

        int count = 0;
        if (_forcedComplete) count = _text.Length;
        else
            foreach (var s in _plan)
                if (s.Start <= elapsed) count = s.CharIndex + 1;
        count = Math.Clamp(count, 0, _text.Length);

        if (count != _revealed)
        {
            _revealed = count;
            _shown.Text = _text[..count];
            _hidden.Text = _text[count..];
        }

        if (!IsComplete && (count >= _text.Length && (elapsed >= _revealEnd || _forcedComplete)))
        {
            IsComplete = true;
            _completedAt = now;
            _more.Visibility = Visibility.Visible;
        }
        if (IsComplete && now - _completedAt >= _linger) IsFinished = true;
    }

    /// <summary>Ouverture de la « bouche » (0 à 1) pendant la syllabe en cours, pour faire hocher la tête.</summary>
    public double TalkLevel(double now)
    {
        if (_startedAt is not { } start || IsComplete || _forcedComplete) return 0;
        double elapsed = now - start;
        foreach (var s in _plan)
        {
            if (elapsed < s.Start) break;
            if (elapsed < s.Start + s.Duration)
                return s.Silent || s.Duration <= 0 ? 0 : Math.Sin(Math.PI * (elapsed - s.Start) / s.Duration);
        }
        return 0;
    }

    /// <summary>Place la pointe de la queue au point (x, y) en pixels physiques, sans sortir de la zone donnée.</summary>
    public void PlaceTipAt(double x, double y, RectI? area)
    {
        double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        double w = ActualWidth * dpi, h = ActualHeight * dpi;
        if (w <= 0 || h <= 0) return;
        double left = x - w / 2;
        double top = y - h + 10 * dpi;
        if (area is { } a)
        {
            left = Math.Clamp(left, a.Left + 4, Math.Max(a.Left + 4, a.Right - w - 4));
            top = Math.Clamp(top, a.Top + 4, Math.Max(a.Top + 4, a.Bottom - h - 4));
        }
        Native.SetWindowPos(Handle, IntPtr.Zero, (int)Math.Round(left), (int)Math.Round(top), 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | Native.SWP_NOZORDER);
    }
}
