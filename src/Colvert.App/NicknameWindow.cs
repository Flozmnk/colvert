using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Colvert.App.Speech;

namespace Colvert.App;

/// <summary>Au premier lancement : « Et toi, tu t'appelles comment ? ». La seule fenêtre de Colvert qui prend le clavier.</summary>
public sealed class NicknameWindow : Window
{
    private readonly TextBox _box;
    private bool _submitted;

    public event Action<string>? Submitted;

    public NicknameWindow()
    {
        Title = "Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;

        _box = new TextBox
        {
            FontFamily = BubbleStyle.Font,
            FontSize = 16,
            Foreground = BubbleStyle.Text,
            Background = BubbleStyle.White,
            BorderBrush = BubbleStyle.CreamBorder,
            BorderThickness = new Thickness(1.5),
            Padding = new Thickness(10, 6, 10, 6),
            Width = 200,
            MaxLength = 24,
        };
        _box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) Submit();
            if (e.Key == Key.Escape) Submit();
        };

        var ok = new Button
        {
            Content = "C'est moi !",
            FontFamily = BubbleStyle.Font,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = BubbleStyle.White,
            Background = BubbleStyle.Tag,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(14, 6, 14, 6),
            Margin = new Thickness(10, 0, 0, 0),
            Cursor = Cursors.Hand,
        };
        ok.Click += (_, _) => Submit();

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        row.Children.Add(_box);
        row.Children.Add(ok);

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = "Ton surnom :",
            FontFamily = BubbleStyle.Font,
            FontSize = 14,
            Foreground = BubbleStyle.TextSoft,
        });
        panel.Children.Add(row);

        var card = new Border
        {
            Background = BubbleStyle.Cream,
            BorderBrush = BubbleStyle.CreamBorder,
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(18, 20, 18, 16),
            Margin = new Thickness(0, 12, 0, 0),
            Child = panel,
        };
        var layer = new Grid { Effect = BubbleStyle.Shadow() };
        layer.Children.Add(card);
        layer.Children.Add(BubbleStyle.NameTag());
        Content = new Border { Padding = new Thickness(14), Child = layer };

        Loaded += (_, _) =>
        {
            Activate();
            _box.Focus();
            Keyboard.Focus(_box);
        };
        Closed += (_, _) => Submit();
    }

    private void Submit()
    {
        if (_submitted) return;
        _submitted = true;
        var name = _box.Text.Trim();
        Submitted?.Invoke(string.IsNullOrEmpty(name) ? "toi" : name);
        if (IsLoaded) Close();
    }
}
