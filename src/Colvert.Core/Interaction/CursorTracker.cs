namespace Colvert.Core.Interaction;

public readonly record struct RectD(double Left, double Top, double Right, double Bottom)
{
    public double CenterX => (Left + Right) / 2;
    public double CenterY => (Top + Bottom) / 2;
    public bool Contains(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;
}

public enum CursorEvent { None, Petting, Rush, ClickSpam }

/// <summary>Lit les gestes de la souris autour de Colvert : caresse, curseur qui fonce, clics en rafale.</summary>
public sealed class CursorTracker
{
    public const double PetSpeedMax = 300;      // px/s à 100 %
    public const double PetSpeedMin = 25;       // un curseur immobile ne caresse pas
    public const double PetHoldSeconds = 1.5;
    public const double RushSpeed = 2500;
    public const double RushRadius = 150;
    public const double RushCooldown = 2;
    public const double NearRadius = 300;
    public const int SpamClicks = 6;            // « plus de 5 en 3 s »
    public const double SpamWindow = 3;

    private readonly LinkedList<(double x, double y, double t)> _samples = new();
    private readonly List<double> _clicks = new();
    private double _hoverTime;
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

        // Caresse = la souris bouge doucement sur lui (immobile : le temps est suspendu ; trop vite : on recommence).
        if (pet.Contains(x, y) && speed < PetSpeedMax * scale)
        {
            if (speed >= PetSpeedMin * scale) _hoverTime += frame;
            if (_hoverTime >= PetHoldSeconds - 1e-9)
            {
                _hoverTime = 0;
                return CursorEvent.Petting;
            }
        }
        else
        {
            _hoverTime = 0;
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
