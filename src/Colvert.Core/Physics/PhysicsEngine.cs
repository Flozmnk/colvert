using Colvert.Core.World;

namespace Colvert.Core.Physics;

/// <summary>Un objet qui tombe : Colvert, un aliment, la balle. (X, Y) = point entre les pieds.</summary>
public sealed class Body
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Vx { get; set; }
    public double Vy { get; set; }
    public bool Grounded { get; set; }
    public long? StandingOn { get; set; }
    /// <summary>Position X relative au bord gauche de la fenêtre porteuse.</summary>
    public double AnchorDx { get; set; }
    public bool Held { get; set; }

    public void Drop()
    {
        Grounded = false;
        StandingOn = null;
    }
}

/// <summary>Valeurs à l'échelle 100 % (multipliées par l'échelle de l'écran courant).</summary>
public sealed record PhysicsParams(
    double Gravity = 2200,
    double MaxFall = 2500,
    double AirDrag = 0.6,
    double Restitution = 0,
    double GroundFriction = 1.0,
    double HalfWidth = 40,
    double Height = 120,
    double MinBounce = 150);

public readonly record struct StepResult(bool Landed, double ImpactSpeed, bool LostSupport, bool Rescued);

public static class PhysicsEngine
{
    public static StepResult Step(Body b, IReadOnlyList<Platform> platforms, IReadOnlyList<MonitorInfo> monitors,
        PhysicsParams p, double dt)
    {
        if (b.Held)
        {
            b.Drop();
            b.Vy = 0;
            return default;
        }
        if (dt <= 0) return default;

        MonitorInfo? mon = null;
        if (monitors.Count > 0)
        {
            mon = FindByX(monitors, b.X, b.Y);
            if (mon is null || b.Y > mon.Bounds.Bottom + 200 * mon.Scale)
                return Rescue(b, monitors, p);
        }
        double scale = mon?.Scale ?? 1.0;

        bool landed = false, lost = false;
        double impact = 0;

        if (b.Grounded)
        {
            var owned = platforms.Where(q => q.OwnerId == b.StandingOn).ToList();
            double x = owned.Count > 0 ? owned[0].OwnerLeft + b.AnchorDx : b.X;
            x += b.Vx * dt;
            x = ClampX(b, x, monitors, mon, p, scale);

            var support = owned.Where(q => q.ContainsX(x)).Cast<Platform?>().FirstOrDefault();
            if (support is { } s)
            {
                b.X = x;
                b.Y = s.Y;
                b.Vy = 0;
                b.AnchorDx = x - s.OwnerLeft;
                b.Vx *= Math.Max(0, 1 - p.GroundFriction * dt);
            }
            else
            {
                b.X = x;
                b.Drop();
                b.Vy = 0;
                lost = true;
            }
            return new StepResult(false, 0, lost, false);
        }

        // En l'air : intégration exacte pour une gravité constante (vitesse moyenne sur le pas).
        double vyOld = b.Vy;
        b.Vy = Math.Min(b.Vy + p.Gravity * scale * dt, p.MaxFall * scale);
        b.Vx *= Math.Max(0, 1 - p.AirDrag * dt);

        double yPrev = b.Y, xPrev = b.X;
        double xNew = ClampX(b, b.X + b.Vx * dt, monitors, mon, p, scale);
        double yNew = b.Y + (vyOld + b.Vy) / 2 * dt;

        if (mon is not null)
        {
            double ceiling = mon.Bounds.Top + p.Height * scale;
            if (yNew < ceiling) { yNew = ceiling; b.Vy = Math.Max(b.Vy, 0); }
        }

        Platform? hit = null;
        double xHit = xNew;
        if (b.Vy > 0 && yNew > yPrev)
        {
            foreach (var q in platforms)
            {
                if (q.Y < yPrev || q.Y > yNew || (hit is not null && q.Y >= hit.Value.Y)) continue;
                // Position horizontale au moment exact où il traverse la hauteur de la plateforme.
                double x = xPrev + (xNew - xPrev) * ((q.Y - yPrev) / (yNew - yPrev));
                if (!q.ContainsX(x)) continue;
                hit = q;
                xHit = x;
            }
        }

        b.X = hit is null ? xNew : xHit;
        if (hit is { } h)
        {
            xNew = xHit;
            landed = true;
            impact = b.Vy;
            b.Y = h.Y;
            if (p.Restitution > 0 && impact * p.Restitution > p.MinBounce * scale)
            {
                b.Vy = -impact * p.Restitution;
            }
            else
            {
                b.Vy = 0;
                if (p.Restitution <= 0) b.Vx = 0;
                b.Grounded = true;
                b.StandingOn = h.OwnerId;
                b.AnchorDx = xNew - h.OwnerLeft;
            }
        }
        else
        {
            b.Y = yNew;
        }
        return new StepResult(landed, impact, false, false);
    }

    /// <summary>Garde l'objet dans les écrans ; passe d'un écran à un écran voisin s'ils se touchent.</summary>
    private static double ClampX(Body b, double x, IReadOnlyList<MonitorInfo> monitors, MonitorInfo? current,
        PhysicsParams p, double scale)
    {
        if (current is null) return x;
        var m = FindByX(monitors, x, b.Y) ?? current;
        double margin = p.HalfWidth * scale;
        double probeY = b.Y - 1;

        double lo = HasNeighbour(monitors, m, left: true, probeY) ? double.NegativeInfinity : m.Bounds.Left + margin;
        double hi = HasNeighbour(monitors, m, left: false, probeY) ? double.PositiveInfinity : m.Bounds.Right - margin;

        if (x < lo || x > hi)
        {
            x = Math.Clamp(x, lo, hi);
            b.Vx = p.Restitution > 0 ? -b.Vx * p.Restitution : 0;
        }
        return x;
    }

    private static bool HasNeighbour(IReadOnlyList<MonitorInfo> monitors, MonitorInfo m, bool left, double y)
    {
        foreach (var n in monitors)
        {
            if (ReferenceEquals(n, m) || n.Index == m.Index) continue;
            bool vertical = n.Bounds.Top <= y && y < n.Bounds.Bottom;
            if (!vertical) continue;
            if (left && Math.Abs(n.Bounds.Right - m.Bounds.Left) <= 2) return true;
            if (!left && Math.Abs(n.Bounds.Left - m.Bounds.Right) <= 2) return true;
        }
        return false;
    }

    /// <summary>L'écran dont la largeur contient x ; s'il y en a plusieurs (écrans empilés), celui qui contient y.</summary>
    public static MonitorInfo? FindByX(IReadOnlyList<MonitorInfo> monitors, double x, double y)
    {
        MonitorInfo? byX = null;
        foreach (var m in monitors)
        {
            if (x < m.Bounds.Left || x >= m.Bounds.Right) continue;
            if (y >= m.Bounds.Top && y < m.Bounds.Bottom + 1) return m;
            byX ??= m;
        }
        return byX;
    }

    private static StepResult Rescue(Body b, IReadOnlyList<MonitorInfo> monitors, PhysicsParams p)
    {
        var nearest = monitors
            .OrderBy(m => b.X < m.Bounds.Left ? m.Bounds.Left - b.X : b.X >= m.Bounds.Right ? b.X - m.Bounds.Right : 0)
            .ThenBy(m => m.Index)
            .First();
        double margin = p.HalfWidth * nearest.Scale;
        b.X = Math.Clamp(b.X, nearest.WorkArea.Left + margin, nearest.WorkArea.Right - margin);
        b.Y = nearest.WorkArea.Top + p.Height * nearest.Scale;
        b.Vx = 0;
        b.Vy = 0;
        b.Drop();
        return new StepResult(false, 0, false, true);
    }
}
