using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Colvert.App.Props;
using Colvert.App.Speech;
using Colvert.Core.Life;

namespace Colvert.App;

/// <summary>Les réglages choisis par Flo.</summary>
public sealed record Settings(string? Nickname, string? UserBirthday, double SizeFactor, bool VoiceOn, double Volume,
    bool TeasingOn, bool StartWithWindows);

/// <summary>Fenêtre de réglages, claire et aérée, dans le même style que la fiche.</summary>
public sealed class SettingsWindow : Window
{
    private readonly TextBox _nickname;
    private readonly TextBox _birthday;
    private readonly TextBlock _birthdayHint;
    private readonly ToggleButton[] _sizes;
    private readonly CheckBox _voice;
    private readonly Slider _volume;
    private readonly CheckBox _teasing;
    private readonly CheckBox _startup;
    private static readonly double[] SizeValues = { 0.8, 1.0, 1.25 };

    public event Action<Settings>? Saved;

    public SettingsWindow(Settings current, int friendshipLevel)
    {
        Title = "Réglages de Colvert";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = true;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        _nickname = Input(current.Nickname ?? "", 24);
        _birthday = Input(current.UserBirthday ?? "", 5);
        _birthday.Width = 90;
        _birthdayHint = Small("jour-mois, par exemple 14-03");

        var sizeRow = new StackPanel { Orientation = Orientation.Horizontal };
        _sizes = new[] { "Petit", "Moyen", "Grand" }.Select(Toggle).ToArray();
        int selected = Array.IndexOf(SizeValues, SizeValues.OrderBy(v => Math.Abs(v - current.SizeFactor)).First());
        for (int i = 0; i < _sizes.Length; i++)
        {
            int index = i;
            _sizes[i].IsChecked = i == selected;
            _sizes[i].Click += (_, _) => { for (int j = 0; j < _sizes.Length; j++) _sizes[j].IsChecked = j == index; };
            sizeRow.Children.Add(_sizes[i]);
        }

        _voice = Check("Sa voix (le babillage)", current.VoiceOn);
        _volume = new Slider { Minimum = 0.1, Maximum = 1, Value = Math.Clamp(current.Volume, 0.1, 1), Width = 200, Margin = new Thickness(26, 4, 0, 0) };
        _teasing = Check("Mode taquin : il pousse un peu tes fenêtres quand il est vraiment collant", current.TeasingOn);
        if (friendshipLevel < 7)
        {
            _teasing.ToolTip = "Disponible à partir de 7 cœurs d'amitié";
            _teasing.Content = $"{_teasing.Content} (à partir de 7 cœurs)";
        }
        _startup = Check("Lancer Colvert à l'ouverture de Windows", current.StartWithWindows);

        var form = new StackPanel { Width = 380 };
        form.Children.Add(Header());
        form.Children.Add(SectionLabel("Ton surnom"));
        form.Children.Add(_nickname);
        form.Children.Add(SectionLabel("Ton anniversaire"));
        var bRow = new StackPanel { Orientation = Orientation.Horizontal };
        bRow.Children.Add(_birthday);
        _birthdayHint.Margin = new Thickness(10, 0, 0, 0);
        _birthdayHint.VerticalAlignment = VerticalAlignment.Center;
        bRow.Children.Add(_birthdayHint);
        form.Children.Add(bRow);
        form.Children.Add(SectionLabel("Taille de Colvert"));
        form.Children.Add(sizeRow);
        form.Children.Add(SectionLabel("Son"));
        form.Children.Add(_voice);
        form.Children.Add(_volume);
        form.Children.Add(SectionLabel("Comportement"));
        form.Children.Add(_teasing);
        form.Children.Add(_startup);
        form.Children.Add(Small("Ne pas déranger : Ctrl+Alt+C (ou clic droit sur Colvert)").Also(t => t.Margin = new Thickness(0, 14, 0, 0)));
        form.Children.Add(Buttons());

        var card = new Border
        {
            Background = BubbleStyle.White,
            BorderBrush = BubbleStyle.Make("#F0E6D2"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(26),
            Padding = new Thickness(28, 22, 28, 22),
            Child = form,
            Effect = BubbleStyle.Shadow(),
        };
        Content = new Border { Padding = new Thickness(18), Child = card };

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is not TextBox) DragMove();
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    private UIElement Header()
    {
        var title = new TextBlock
        {
            Text = "Réglages",
            FontFamily = BubbleStyle.Font,
            FontSize = 22,
            FontWeight = FontWeights.SemiBold,
            Foreground = BubbleStyle.Text,
            Margin = new Thickness(0, 0, 0, 6),
        };
        return title;
    }

    private UIElement Buttons()
    {
        var cancel = MakeButton("Annuler", BubbleStyle.Make("#F3EEE4"), BubbleStyle.Text);
        cancel.Click += (_, _) => Close();
        var save = MakeButton("Enregistrer", BubbleStyle.Tag, BubbleStyle.White);
        save.Click += (_, _) => Save();
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 22, 0, 0) };
        row.Children.Add(cancel);
        row.Children.Add(save);
        return row;
    }

    private void Save()
    {
        string birthday = _birthday.Text.Trim();
        if (birthday.Length > 0 && Occasions.ParseDayMonth(birthday) is null)
        {
            _birthdayHint.Text = "Hmm, je n'ai pas compris cette date (jour-mois).";
            _birthdayHint.Foreground = BubbleStyle.Make("#D9604F");
            return;
        }
        int size = Array.FindIndex(_sizes, s => s.IsChecked == true);
        Saved?.Invoke(new Settings(
            string.IsNullOrWhiteSpace(_nickname.Text) ? null : _nickname.Text.Trim(),
            birthday.Length == 0 ? null : birthday,
            SizeValues[size < 0 ? 1 : size],
            _voice.IsChecked == true,
            _volume.Value,
            _teasing.IsChecked == true,
            _startup.IsChecked == true));
        Close();
    }

    private static TextBlock SectionLabel(string text) => new()
    {
        Text = text,
        FontFamily = BubbleStyle.Font,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        Foreground = BubbleStyle.Text,
        Margin = new Thickness(0, 16, 0, 6),
    };

    private static TextBlock Small(string text) => new()
    {
        Text = text,
        FontFamily = BubbleStyle.Font,
        FontSize = 12,
        Foreground = BubbleStyle.TextSoft,
        TextWrapping = TextWrapping.Wrap,
    };

    private static TextBox Input(string value, int max) => new()
    {
        Text = value,
        MaxLength = max,
        FontFamily = BubbleStyle.Font,
        FontSize = 14,
        Foreground = BubbleStyle.Text,
        Background = BubbleStyle.Make("#FFFCF5"),
        BorderBrush = BubbleStyle.CreamBorder,
        BorderThickness = new Thickness(1.5),
        Padding = new Thickness(10, 6, 10, 6),
    };

    private static CheckBox Check(string text, bool value) => new()
    {
        Content = text,
        IsChecked = value,
        FontFamily = BubbleStyle.Font,
        FontSize = 13,
        Foreground = BubbleStyle.Text,
        Margin = new Thickness(0, 4, 0, 4),
        VerticalContentAlignment = VerticalAlignment.Center,
    };

    private static ToggleButton Toggle(string text) => new()
    {
        Content = text,
        FontFamily = BubbleStyle.Font,
        FontSize = 13,
        Padding = new Thickness(16, 6, 16, 6),
        Margin = new Thickness(0, 0, 8, 0),
        Background = BubbleStyle.Make("#FFF8E7"),
        BorderBrush = BubbleStyle.CreamBorder,
        Foreground = BubbleStyle.Text,
        Cursor = Cursors.Hand,
    };

    private static Button MakeButton(string text, Brush background, Brush foreground) => new()
    {
        Content = text,
        FontFamily = BubbleStyle.Font,
        FontSize = 14,
        FontWeight = FontWeights.SemiBold,
        Background = background,
        Foreground = foreground,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(18, 7, 18, 7),
        Margin = new Thickness(10, 0, 0, 0),
        Cursor = Cursors.Hand,
    };
}
