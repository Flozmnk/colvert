using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Colvert.App.Skins;
using Colvert.App.Win32;
using Colvert.Core.Animation;
using Colvert.Core.Behavior;

namespace Colvert.App;

/// <summary>Une image d'une animation des planches de Flo (clip), prête à dessiner.</summary>
public sealed record ClipFrame(string Key, BitmapSource Image, double FootY, double Scale, bool Mirror);

/// <summary>Tout ce qu'il faut pour dessiner une image de Colvert. Avec <see cref="Clip"/>, on dessine l'image du clip
/// au lieu du pantin (pose découpée en corps, tête et pattes).</summary>
public readonly record struct PetFrame(Pose Pose, AnimTransform Body, HeadTransform Head, LimbPose Limbs, int Facing,
    EmoteKind Emote, double EmoteTime, double Time, ClipFrame? Clip = null);

/// <summary>
/// La petite fenêtre transparente où vit Colvert. Elle ne prend jamais le focus, n'apparaît ni dans
/// la barre des tâches ni dans Alt+Tab, et se place en pixels physiques (les pieds de Colvert = un point).
/// Le corps et la tête sont deux calques (la tête bouge seule autour du cou) ; deux jeux de calques
/// permettent un fondu entre deux poses ; les emotes sont dessinées par-dessus.
/// </summary>
public sealed class PetWindow : Window
{
    public const double DisplayHeight = 110;   // DIP, pour l'image de référence (vue de face)
    private const double BoxWidth = 240, BoxHeight = 230, FootMargin = 8;
    private const double DragThreshold = 6;    // DIP
    private const double FadeSeconds = 0.12, PopSeconds = 0.16, TurnSeconds = 0.16;

    private readonly Skin _skin;
    private readonly Rig[] _rigs = { new(), new() };
    private int _current;
    private string? _currentKey;
    private double _poseChangedAt = double.NegativeInfinity;
    private readonly EmoteLayer _emotes = new();
    private double _turn = 1;          // -1 … 1 : demi-tour animé (le sprite s'aplatit puis se retourne)
    private double _lastRenderTime = double.NaN;

    private int _lastLeft = int.MinValue, _lastTop = int.MinValue;
    private bool _pressed, _dragging;
    private (int x, int y) _pressPoint;

    public event Action? Grabbed;
    public event Action? Released;
    public event Action? Clicked;
    public event Action? RightClicked;

    public PetWindow(Skin skin)
    {
        _skin = skin;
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

        var canvas = new Canvas { Width = BoxWidth, Height = BoxHeight };
        foreach (var rig in _rigs) canvas.Children.Add(rig.Root);
        canvas.Children.Add(_emotes.Root);
        Content = canvas;

        SourceInitialized += (_, _) =>
            Native.AddExStyle(Handle, Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);

        MouseLeftButtonDown += OnLeftDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnLeftUp;
        MouseRightButtonUp += (_, e) => { e.Handled = true; RightClicked?.Invoke(); };
        LostMouseCapture += (_, _) => EndDrag();
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;
    public bool IsDragging => _dragging;
    private double DpiScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    /// <summary>Multiplicateur de taille choisi dans les réglages (petit, moyen, grand).</summary>
    public double SizeFactor { get; set; } = 1.0;

    /// <summary>Force le rechargement de la pose (après un changement de taille).</summary>
    public void ResetPose() => _currentKey = null;

    /// <summary>Place la fenêtre pour que les pieds de Colvert soient au point (feetX, feetY), en pixels physiques.</summary>
    public void Place(double feetX, double feetY)
    {
        double dpi = DpiScale;
        int left = (int)Math.Round(feetX - BoxWidth * dpi / 2);
        int top = (int)Math.Round(feetY - (BoxHeight - FootMargin) * dpi);
        if (left == _lastLeft && top == _lastTop) return;
        _lastLeft = left;
        _lastTop = top;
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, left, top, 0, 0,
            Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
    }

    /// <summary>Repasse au premier plan (d'autres fenêtres « toujours visibles » peuvent passer devant).</summary>
    public void EnsureTopmost() =>
        Native.SetWindowPos(Handle, Native.HWND_TOPMOST, 0, 0, 0, 0,
            Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);

    public void Render(PetFrame f)
    {
        string key = f.Clip is { } clip ? "clip:" + clip.Key : "pose:" + f.Pose;
        if (key != _currentKey)
        {
            bool first = _currentKey is null;
            _currentKey = key;
            _current = 1 - _current;
            if (f.Clip is { } c)
                _rigs[_current].SetFrame(_skin, c, SizeFactor, BoxWidth, BoxHeight - FootMargin);
            else
                _rigs[_current].SetPose(_skin, f.Pose, SizeFactor, BoxWidth, BoxHeight - FootMargin);
            _poseChangedAt = first ? double.NegativeInfinity : f.Time;
        }
        else if (f.Clip is { } c)
        {
            _rigs[_current].SwapFrame(c.Image);   // image suivante du même clip : pas de fondu
        }

        double since = f.Time - _poseChangedAt;
        double fade = Math.Clamp(since / FadeSeconds, 0, 1);
        double pop = since < PopSeconds ? 1 + 0.06 * (1 - since / PopSeconds) : 1;

        bool mirror = f.Clip is { } cm ? cm.Mirror
            : f.Facing > 0 && _skin.ProfileFacesLeft && f.Pose is Pose.Profile or Pose.ThreeQuarter or Pose.Walk;
        // Demi-tour : au lieu de basculer d'un coup, le sprite se rétrécit à plat puis s'ouvre dans l'autre sens.
        double frameDt = double.IsNaN(_lastRenderTime) ? 1 : Math.Clamp(f.Time - _lastRenderTime, 0, 0.1);
        _lastRenderTime = f.Time;
        double targetTurn = mirror ? -1 : 1;
        double turnStep = 2 * frameDt / TurnSeconds;
        _turn = Math.Abs(targetTurn - _turn) <= turnStep ? targetTurn : _turn + Math.Sign(targetTurn - _turn) * turnStep;
        double turnScale = Math.Abs(_turn) < 0.08 ? 0.08 * Math.Sign(_turn == 0 ? targetTurn : _turn) : _turn;

        var cur = _rigs[_current];
        var prev = _rigs[1 - _current];
        cur.Apply(f.Body, f.Clip is null ? f.Head : HeadTransform.Identity, f.Clip is null ? f.Limbs : default,
            turnScale, pop, fade);
        prev.Root.Opacity = 1 - fade;
        if (fade >= 1) prev.Root.Visibility = Visibility.Hidden;

        _emotes.Render(f.Emote, f.EmoteTime, BoxWidth / 2, cur.HeadTopY + f.Body.OffsetY + f.Head.OffsetY);
    }

    // ---------------------------------------------------------------- souris

    private void OnLeftDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _pressed = true;
        _dragging = false;
        _pressPoint = SystemState.CursorPos();
        CaptureMouse();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (!_pressed || _dragging) return;
        var (x, y) = SystemState.CursorPos();
        double threshold = DragThreshold * DpiScale;
        double dx = x - _pressPoint.x, dy = y - _pressPoint.y;
        if (dx * dx + dy * dy >= threshold * threshold)
        {
            _dragging = true;
            Grabbed?.Invoke();
        }
    }

    private void OnLeftUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        bool wasDragging = _dragging;
        bool wasPressed = _pressed;
        _pressed = false;
        _dragging = false;
        if (IsMouseCaptured) ReleaseMouseCapture();
        if (wasDragging) Released?.Invoke();
        else if (wasPressed) Clicked?.Invoke();
    }

    private void EndDrag()
    {
        if (!_dragging) { _pressed = false; return; }
        _pressed = false;
        _dragging = false;
        Released?.Invoke();
    }

    // ---------------------------------------------------------------- calques

    /// <summary>Un jeu de calques pour une pose : corps + tête (ou image entière si la pose n'est pas découpée).</summary>
    private sealed class Rig
    {
        private readonly Canvas _sprite = new();
        private readonly Image _body = new();
        private readonly Image _head = new();
        private readonly Image[] _feet = { new(), new() };
        private readonly (RotateTransform rotate, TranslateTransform move)[] _footTransforms =
            { (new RotateTransform(), new TranslateTransform()), (new RotateTransform(), new TranslateTransform()) };
        private ImageSource? _headOpen, _headBlink;
        private readonly ScaleTransform _scale = new();
        private readonly RotateTransform _rotate = new();
        private readonly TranslateTransform _translate = new();
        private readonly RotateTransform _headRotate = new();
        private readonly TranslateTransform _headTranslate = new();
        private double _width, _height;

        public Rig()
        {
            RenderOptions.SetBitmapScalingMode(_body, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(_head, BitmapScalingMode.HighQuality);
            for (int i = 0; i < _feet.Length; i++)
            {
                RenderOptions.SetBitmapScalingMode(_feet[i], BitmapScalingMode.HighQuality);
                var g = new TransformGroup();
                g.Children.Add(_footTransforms[i].rotate);
                g.Children.Add(_footTransforms[i].move);
                _feet[i].RenderTransform = g;
            }
            var headGroup = new TransformGroup();
            headGroup.Children.Add(_headRotate);
            headGroup.Children.Add(_headTranslate);
            _head.RenderTransform = headGroup;

            // Les pattes passent derrière le corps (elles sortent par le dessous), la tête par-dessus tout.
            _sprite.Children.Add(_feet[0]);
            _sprite.Children.Add(_feet[1]);
            _sprite.Children.Add(_body);
            _sprite.Children.Add(_head);
            var group = new TransformGroup();
            group.Children.Add(_scale);
            group.Children.Add(_rotate);
            group.Children.Add(_translate);
            _sprite.RenderTransform = group;
            Root.Children.Add(_sprite);
            Root.Visibility = Visibility.Hidden;
        }

        public Canvas Root { get; } = new();

        /// <summary>Haut de la tête (DIP dans la fenêtre), pour placer les emotes.</summary>
        public double HeadTopY { get; private set; }

        public void SetPose(Skin skin, Pose pose, double sizeFactor, double boxWidth, double feetY)
        {
            var sp = skin.Get(pose);
            var full = sp.Frames[0];
            double k = DisplayHeight / skin.ReferenceHeight * sp.Scale * sizeFactor;
            _width = full.PixelWidth * k;
            _height = full.PixelHeight * k;

            _body.Source = sp.HasLayers ? sp.Body : full;
            _headOpen = sp.HasLayers ? sp.Head : null;
            _headBlink = sp.HasLayers ? sp.Blink : null;
            _head.Source = _headOpen;
            var feet = sp.HasLayers ? sp.Feet ?? Array.Empty<SkinFoot>() : Array.Empty<SkinFoot>();
            for (int i = 0; i < _feet.Length; i++)
            {
                if (i < feet.Count)
                {
                    _feet[i].Source = feet[i].Image;
                    _footTransforms[i].rotate.CenterX = feet[i].PivotX * _width;
                    _footTransforms[i].rotate.CenterY = feet[i].PivotY * _height;
                    _feet[i].Visibility = Visibility.Visible;
                }
                else
                {
                    _feet[i].Source = null;
                    _feet[i].Visibility = Visibility.Collapsed;
                }
            }
            foreach (var img in new[] { _body, _head, _feet[0], _feet[1] })
            {
                img.Width = _width;
                img.Height = _height;
            }
            _headRotate.CenterX = sp.PivotX * _width;
            _headRotate.CenterY = sp.NeckY * _height;

            _sprite.Width = _width;
            _sprite.Height = _height;
            double left = (boxWidth - _width) / 2;
            double top = feetY - sp.FootY * _height;
            Canvas.SetLeft(_sprite, left);
            Canvas.SetTop(_sprite, top);
            _sprite.RenderTransformOrigin = new Point(0.5, sp.FootY);
            HeadTopY = top + 6 * k;

            Root.Visibility = Visibility.Visible;
            Root.Opacity = 0;
        }

        /// <summary>Une image de clip : une seule couche (corps, tête, pattes et effets sont dessinés ensemble).</summary>
        public void SetFrame(Skin skin, ClipFrame clip, double sizeFactor, double boxWidth, double feetY)
        {
            double k = DisplayHeight / skin.ReferenceHeight * clip.Scale * sizeFactor;
            _width = clip.Image.PixelWidth * k;
            _height = clip.Image.PixelHeight * k;
            _body.Source = clip.Image;
            _headOpen = null;
            _headBlink = null;
            _head.Source = null;
            foreach (var f in _feet)
            {
                f.Source = null;
                f.Visibility = Visibility.Collapsed;
            }
            foreach (var img in new[] { _body, _head })
            {
                img.Width = _width;
                img.Height = _height;
            }
            _sprite.Width = _width;
            _sprite.Height = _height;
            double left = (boxWidth - _width) / 2;
            double top = feetY - clip.FootY * _height;
            Canvas.SetLeft(_sprite, left);
            Canvas.SetTop(_sprite, top);
            _sprite.RenderTransformOrigin = new Point(0.5, clip.FootY);
            HeadTopY = top + 6 * k;
            Root.Visibility = Visibility.Visible;
            Root.Opacity = 0;
        }

        public void SwapFrame(ImageSource image)
        {
            if (!ReferenceEquals(_body.Source, image)) _body.Source = image;
        }

        public void Apply(AnimTransform body, HeadTransform head, LimbPose limbs, double turn, double pop, double opacity)
        {
            Root.Visibility = Visibility.Visible;
            Root.Opacity = opacity;
            var blinkSource = limbs.Blink && _headBlink is not null ? _headBlink : _headOpen;
            if (!ReferenceEquals(_head.Source, blinkSource)) _head.Source = blinkSource;
            var feet = new[] { limbs.Foot1, limbs.Foot2 };
            for (int i = 0; i < _feet.Length; i++)
            {
                _footTransforms[i].rotate.Angle = feet[i].RotationDeg;
                _footTransforms[i].move.X = feet[i].Dx;
                _footTransforms[i].move.Y = feet[i].Dy;
            }
            _scale.ScaleX = body.ScaleX * pop * turn;
            _scale.ScaleY = body.ScaleY * pop;
            _rotate.Angle = body.RotationDeg;
            _translate.Y = body.OffsetY;
            _headRotate.Angle = head.RotationDeg;
            _headTranslate.Y = head.OffsetY;
        }
    }
}
