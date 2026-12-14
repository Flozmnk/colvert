namespace Colvert.Core.Interaction;

public readonly record struct RectD(double Left, double Top, double Right, double Bottom)
{
    public double CenterX => (Left + Right) / 2;
    public double CenterY => (Top + Bottom) / 2;
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

public enum CursorEvent { None, Petting, Rush, ClickSpam, Tickle }

/// <summary>Lit les gestes de la souris autour de Colvert : caresse, curseur qui fonce, clics en rafale.</summary>
public sealed class CursorTracker
{
    public const double PetSpeedMax = 500;      // px/s à 100 %
    public const double PetSpeedMin = 8;        // un curseur tout à fait immobile ne caresse pas
    public const double PetFirstSeconds = 0.5;  // la première caresse arrive vite…
    public const double PetHoldSeconds = 1.2;   // … puis une toutes les 1,2 s
    public const double TickleSpeed = 600;      // chatouilles : va-et-vient rapide sur lui
    public const int TickleFlips = 4;
    public const double TickleWindow = 1.2;
    public const double RushSpeed = 2500;
    public const double RushRadius = 150;
    public const double RushCooldown = 2;
    public const double NearRadius = 300;
    public const int SpamClicks = 6;            // « plus de 5 en 3 s »
    public const double SpamWindow = 3;

    private readonly LinkedList<(double x, double y, double t)> _samples = new();
    private readonly List<double> _clicks = new();
    private double _hoverTime;
    private bool _firstPetDone;
    private readonly List<double> _flips = new();
    private int _lastDir;
    private double _lastTickle = double.NegativeInfinity;
    private double _lastT = double.NaN;
    private double _lastRush = double.NegativeInfinity;

    public bool IsNear { get; private set; }
    public (double vx, double vy) Velocity { get; private set; }

    public CursorEvent Update(double x, double y, double t, RectD pet, double scale)
    {
        _samples.AddLast((x, y, t));
        while (_samples.First is { } first && first.Value.t < t - 0.5) _samples.RemoveFirst();

        double frame = double.IsNaN(_lastT) ? 0 : Math.Clamp(t - _lastT, 0, 0.1);
        _lastT = t;

        var from = _samples.First!.Value;
        foreach (var s in _samples)
            if (s.t >= t - 0.1) { from = s; break; }
        double span = t - from.t;
        Velocity = span > 0 ? ((x - from.x) / span, (y - from.y) / span) : (0, 0);
        double speed = Math.Sqrt(Velocity.vx * Velocity.vx + Velocity.vy * Velocity.vy);

        double dx = pet.CenterX - x, dy = pet.CenterY - y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        IsNear = dist < NearRadius * scale;

        bool inside = pet.Contains(x, y);

        // Chatouilles = va-et-vient rapide sur lui (le sens horizontal s'inverse plusieurs fois).
        if (inside && Math.Abs(Velocity.vx) > TickleSpeed * scale)
        {
            int dir = Math.Sign(Velocity.vx);
            if (_lastDir != 0 && dir != _lastDir) _flips.Add(t);
            _lastDir = dir;
        }
        if (!inside) _lastDir = 0;
        _flips.RemoveAll(f => f < t - TickleWindow);
        if (_flips.Count >= TickleFlips && t - _lastTickle >= 1.5)
        {
            _flips.Clear();
            _lastTickle = t;
            _hoverTime = 0;
            return CursorEvent.Tickle;
        }

        // Caresse = la souris passe doucement sur lui, sans cliquer (immobile : le temps est suspendu).
        if (inside && speed < PetSpeedMax * scale)
        {
            if (speed >= PetSpeedMin * scale) _hoverTime += frame;
            double needed = _firstPetDone ? PetHoldSeconds : PetFirstSeconds;
            if (_hoverTime >= needed - 1e-9)
            {
                _hoverTime = 0;
                _firstPetDone = true;
                return CursorEvent.Petting;
            }
        }
        else if (!inside)
        {
            _hoverTime = 0;
            _firstPetDone = false;
        }

        bool approaching = Velocity.vx * dx + Velocity.vy * dy > 0;
        if (speed > RushSpeed * scale && dist < RushRadius * scale && approaching && t - _lastRush >= RushCooldown)
        {
            _lastRush = t;
            return CursorEvent.Rush;
        }
        return CursorEvent.None;
    }

    public CursorEvent RegisterClick(double t)
    {
        _clicks.Add(t);
        _clicks.RemoveAll(c => c < t - SpamWindow);
        if (_clicks.Count >= SpamClicks)
        {
            _clicks.Clear();
            return CursorEvent.ClickSpam;
        }
        return CursorEvent.None;
    }

    /// <summary>Oublie la caresse en cours (par exemple quand Colvert est attrapé).</summary>
    public void ResetHover() => _hoverTime = 0;
}
