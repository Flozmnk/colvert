using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Colvert.App.Skins;
using Colvert.App.Speech;
using Colvert.Core.Behavior;
using Colvert.Core.Bond;
using Colvert.Core.Life;
using Colvert.Core.Vitals;

namespace Colvert.App;

/// <summary>La fiche de Colvert : jauges, cœurs d'amitié, depuis quand vous êtes amis. Claire et aérée.</summary>
public sealed class StatsWindow : Window
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly SolidColorBrush Track = BubbleStyle.Make("#F3EEE4");
    private static readonly SolidColorBrush HeartOn = BubbleStyle.Make("#F28AA0");
    private static readonly SolidColorBrush HeartOff = BubbleStyle.Make("#EDE3D3");

    private readonly Func<Needs> _needs;
    private readonly Func<Friendship> _friendship;
    private readonly DateTime _birthUtc;
    private readonly TextBlock _subtitle;
    private readonly (Border fill, TextBlock value, Func<Needs, double> read)[] _bars;
    private readonly TextBlock[] _hearts = new TextBlock[Friendship.MaxLevel];
    private readonly TextBlock _progress;
    private readonly Func<IReadOnlyDictionary<string, int>> _collection;
    private readonly WrapPanel _treasures = new() { Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _treasuresTitle;
    private int _treasuresShown = -1;
    private readonly DispatcherTimer _timer;

    public StatsWindow(Skin skin, Func<Needs> needs, Func<Friendship> friendship,
        Func<IReadOnlyDictionary<string, int>> collection, DateTime birthUtc)
    {
        _collection = collection;
        _needs = needs;
        _friendship = friendship;
        _birthUtc = birthUtc;

        Title = "Fiche de Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = true;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = skin.Get(Pose.Front).Frames[0];

        // En-tête
        var portrait = new Image { Source = skin.Get(Pose.Front).Frames[0], Height = 64, Margin = new Thickness(0, 0, 14, 0) };
        RenderOptions.SetBitmapScalingMode(portrait, BitmapScalingMode.HighQuality);
        var name = Text("Colvert", 24, BubbleStyle.Text, FontWeights.SemiBold);
        _subtitle = Text("", 13, BubbleStyle.TextSoft);
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(name);
        titles.Children.Add(_subtitle);
        var close = new Button
        {
            Content = "×",
            FontSize = 18,
            Foreground = BubbleStyle.TextSoft,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 0, 8, 2),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = "Fermer",
        };
        close.Click += (_, _) => Close();
        var header = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 20) };
        DockPanel.SetDock(close, Dock.Right);
        DockPanel.SetDock(portrait, Dock.Left);
        header.Children.Add(close);
        header.Children.Add(portrait);
        header.Children.Add(titles);

        // Jauges
        var bars = new StackPanel();
        _bars = new[]
        {
            Bar(bars, "Ventre", "#F4A259", n => n.Satiety),
            Bar(bars, "Énergie", "#7CC6A4", n => n.Energy),
            Bar(bars, "Bonheur", "#F28AA0", n => n.Happiness),
            Bar(bars, "Amusement", "#8AB6F2", n => n.Fun),
        };

        // Amitié
        var heartsRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 4) };
        for (int i = 0; i < _hearts.Length; i++)
        {
            _hearts[i] = Text("♥", 20, HeartOff);
            _hearts[i].Margin = new Thickness(0, 0, 4, 0);
            heartsRow.Children.Add(_hearts[i]);
        }
        _progress = Text("", 12, BubbleStyle.TextSoft);
        var friendshipTitle = Text("Amitié", 13, BubbleStyle.Text, FontWeights.SemiBold);
        friendshipTitle.Margin = new Thickness(0, 22, 0, 0);

        _treasuresTitle = Text("Trésors", 13, BubbleStyle.Text, FontWeights.SemiBold);
        _treasuresTitle.Margin = new Thickness(0, 22, 0, 0);

        var since = Text($"Amis depuis le {birthUtc.ToLocalTime().ToString("d MMMM yyyy", French)}", 12, BubbleStyle.TextSoft);
        since.Margin = new Thickness(0, 18, 0, 0);

        var body = new StackPanel { Width = 320 };
        body.Children.Add(header);
        body.Children.Add(bars);
        body.Children.Add(friendshipTitle);
        body.Children.Add(heartsRow);
        body.Children.Add(_progress);
        body.Children.Add(_treasuresTitle);
        body.Children.Add(_treasures);
        body.Children.Add(since);

        var card = new Border
        {
            Background = BubbleStyle.White,
            BorderBrush = BubbleStyle.Make("#F0E6D2"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(26, 22, 22, 24),
            Child = body,
            Effect = BubbleStyle.Shadow(),
        };
        Content = new Border { Padding = new Thickness(18), Child = card };

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) DragMove();
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        Loaded += (_, _) => { Refresh(); _timer.Start(); };
        Closed += (_, _) => _timer.Stop();
    }

    private static TextBlock Text(string text, double size, Brush color, FontWeight? weight = null) => new()
    {
        Text = text,
        FontFamily = BubbleStyle.Font,
        FontSize = size,
        Foreground = color,
        FontWeight = weight ?? FontWeights.Normal,
    };

    private static (Border, TextBlock, Func<Needs, double>) Bar(Panel parent, string label, string color, Func<Needs, double> read)
    {
        var grid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(92) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });

        var name = Text(label, 13, BubbleStyle.Text);
        name.VerticalAlignment = VerticalAlignment.Center;
        var track = new Border { Background = Track, CornerRadius = new CornerRadius(6), Height = 12 };
        var fill = new Border
        {
            Background = BubbleStyle.Make(color),
            CornerRadius = new CornerRadius(6),
            Height = 12,
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = 0,
        };
        var trackLayer = new Grid { VerticalAlignment = VerticalAlignment.Center };
        trackLayer.Children.Add(track);
        trackLayer.Children.Add(fill);
        var value = Text("", 12, BubbleStyle.TextSoft);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;

        Grid.SetColumn(name, 0);
        Grid.SetColumn(trackLayer, 1);
        Grid.SetColumn(value, 2);
        grid.Children.Add(name);
        grid.Children.Add(trackLayer);
        grid.Children.Add(value);
        parent.Children.Add(grid);
        return (fill, value, read);
    }

    private void Refresh()
    {
        var needs = _needs();
        foreach (var (fill, value, read) in _bars)
        {
            double v = Math.Clamp(read(needs), 0, 100);
            double trackWidth = (fill.Parent as Grid)?.ActualWidth ?? 0;
            fill.Width = Math.Max(12, trackWidth * v / 100);
            value.Text = $"{Math.Round(v)}";
        }

        var f = _friendship();
        for (int i = 0; i < _hearts.Length; i++) _hearts[i].Foreground = i < f.Level ? HeartOn : HeartOff;
        _progress.Text = f.Level >= Friendship.MaxLevel
            ? "Amis pour la vie, héhéhé."
            : $"Prochain cœur : {Math.Round(f.ProgressToNext * 100)} %";

        RefreshTreasures();

        int days = Math.Max(1, (int)Math.Floor((DateTime.UtcNow - _birthUtc).TotalDays) + 1);
        _subtitle.Text = $"Paresseux · {days} jour{(days > 1 ? "s" : "")} avec toi";
    }

    private void RefreshTreasures()
    {
        var owned = _collection();
        int total = owned.Values.Sum();
        if (total == _treasuresShown) return;
        _treasuresShown = total;
        _treasures.Children.Clear();
        _treasuresTitle.Text = $"Trésors ({owned.Count}/{Gifts.Catalog.Count})";
        if (owned.Count == 0)
        {
            _treasures.Children.Add(Text("Pas encore de cadeau… (il en offre à partir de 4 cœurs)", 12, BubbleStyle.TextSoft));
            return;
        }
        foreach (var item in Gifts.Catalog.Where(g => owned.ContainsKey(g.Id)))
        {
            int n = owned[item.Id];
            var pill = new Border
            {
                Background = BubbleStyle.Cream,
                BorderBrush = BubbleStyle.CreamBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 6, 6),
                ToolTip = item.Note,
                Child = Text(n > 1 ? $"{item.Name} ×{n}" : item.Name, 12, BubbleStyle.Text),
            };
            _treasures.Children.Add(pill);
        }
    }
}
