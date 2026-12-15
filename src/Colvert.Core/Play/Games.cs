using Colvert.Core.Geometry;
using Colvert.Core.World;

namespace Colvert.Core.Play;

/// <summary>
/// Une partie de balle : il joue un moment, puis il est fatigué et s'arrête (il ne reste plus bloqué sur la balle).
/// Il reprend goût au jeu après une pause.
/// </summary>
public sealed class PlaySession
{
    public const int MaxFetches = 5;
    public const int MaxKicks = 8;
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(75);
    public static readonly TimeSpan Rest = TimeSpan.FromSeconds(90);
    public const double TiredEnergy = 25;

    private DateTime _start = DateTime.MinValue;
    private DateTime _tiredSince = DateTime.MinValue;

    public int Fetches { get; private set; }
    public int Kicks { get; private set; }
    public bool Tired { get; private set; }

    /// <summary>Vrai une seule fois, au moment où il devient fatigué (pour dire « Pfiou… »).</summary>
    public bool JustGotTired { get; private set; }

    public void Start(DateTime now)
    {
        if (Tired && now - _tiredSince < Rest) return;
        _start = now;
        Fetches = Kicks = 0;
        Tired = false;
    }

    public void RegisterFetch(DateTime now) { Fetches++; Check(now, 100); }
    public void RegisterKick(DateTime now) { Kicks++; Check(now, 100); }

    public void Tick(DateTime now, double energy)
    {
        JustGotTired = false;
        if (Tired)
        {
            if (now - _tiredSince >= Rest)
            {
                // Reposé : nouvelle partie.
                Tired = false;
                Fetches = Kicks = 0;
                _start = now;
            }
            return;
        }
        if (_start != DateTime.MinValue) Check(now, energy);
    }

    private void Check(DateTime now, double energy)
    {
        if (Tired) return;
        if (_start == DateTime.MinValue) _start = now;
        if (Fetches >= MaxFetches || Kicks >= MaxKicks || now - _start >= MaxDuration || energy < TiredEnergy)
        {
            Tired = true;
            JustGotTired = true;
            _tiredSince = now;
        }
    }
}

/// <summary>Friandise tenue au-dessus de lui : peut-il sauter l'attraper ?</summary>
public static class CatchPlanner
{
    public const double Reach = 380;        // hauteur max (px à 100 %) au-dessus de ses pieds
    public const double MinHeight = 70;     // plus bas, il l'attrape sans sauter
    public const double Under = 55;         // il faut être à peu près en dessous

    public enum Verdict { NotAbove, CanJump, TooHigh, InReach }

    public static Verdict Judge(double petX, double feetY, double foodX, double foodY, double scale)
    {
        if (Math.Abs(foodX - petX) > Under * scale) return Verdict.NotAbove;
        double height = feetY - foodY;
        if (height < 0) return Verdict.NotAbove;
        if (height <= MinHeight * scale) return Verdict.InReach;
        return height <= Reach * scale ? Verdict.CanJump : Verdict.TooHigh;
    }

    /// <summary>Vitesse verticale pour que le sommet du saut arrive à la friandise (sa tête ≈ 95 px au-dessus des pieds).</summary>
    public static double JumpSpeed(double feetY, double foodY, double gravity, double scale)
    {
        double rise = Math.Max(10 * scale, feetY - foodY - 85 * scale);
        return -Math.Sqrt(2 * gravity * scale * rise);
    }
}

public enum HideEdge { Left, Right, Bottom }

/// <param name="Facing">Où il regarde : vers l'intérieur de l'écran.</param>
public readonly record struct HideSpot(double X, double Y, int Facing, HideEdge Edge);

/// <summary>Cache-cache : une cachette où on ne voit qu'un bout de lui (au bord de l'écran, ou la tête qui dépasse du bas).</summary>
public static class HideAndSeek
{
    public static readonly TimeSpan GiveUp = TimeSpan.FromSeconds(90);
    public static readonly TimeSpan HintEvery = TimeSpan.FromSeconds(20);

    /// <summary>Pendant le cache-cache il se fait tout petit…</summary>
    public const double Shrink = 0.55;
    /// <summary>… et ne laisse dépasser que ce bout de lui (fraction de sa hauteur ou de sa largeur).</summary>
    public const double Visible = 0.42;
    private const double DuckHeight = 100, DuckHalfWidth = 40;

    /// <param name="size">Sa taille normale (échelle de l'écran × réglage de taille).</param>
    public static HideSpot PickSpot(MonitorInfo m, Random rng, double size)
    {
        double s = size * Shrink;
        var b = m.Bounds;
        var w = m.WorkArea;
        double r = rng.NextDouble();
        // Sur un bord : le centre est placé pour que seule une partie de lui soit à l'écran.
        double edgeShift = (2 * Visible - 1) * DuckHalfWidth * s;
        if (r < 0.3)
            return new HideSpot(b.Left + edgeShift, w.Bottom - 1, 1, HideEdge.Left);
        if (r < 0.6)
            return new HideSpot(b.Right - edgeShift, w.Bottom - 1, -1, HideEdge.Right);
        // En bas : les pieds sous le bord de la barre des tâches, le haut de la tête dépasse.
        double x = w.Left + (w.Right - w.Left) * (0.15 + 0.7 * rng.NextDouble());
        return new HideSpot(x, w.Bottom + (1 - Visible) * DuckHeight * s, rng.Next(2) == 0 ? -1 : 1, HideEdge.Bottom);
    }
}

/// <summary>Une chute de haut fait « aïe ».</summary>
public static class Landing
{
    public const double OuchSpeed = 1300;   // px/s à 100 % (≈ une chute de 380 px)

    public static bool IsHard(double impactSpeed, double scale) => impactSpeed >= OuchSpeed * scale;
}

/// <param name="WallX">Abscisse du bord de la fenêtre où il grimpe.</param>
/// <param name="Side">-1 : il grimpe le long du bord gauche (il est à gauche) ; +1 : bord droit.</param>
public readonly record struct ClimbRoute(long WindowId, double WallX, int Side, double TopY, double LandX);

/// <summary>Escalade : il choisit une fenêtre posée à sa hauteur, grimpe le long d'un bord et s'installe en haut.</summary>
public static class ClimbPlanner
{
    public const double ClimbSpeed = 70;    // px/s à 100 %
    public const double MaxHeight = 900;

    public static ClimbRoute? Find(double petX, double feetY, IReadOnlyList<WindowInfo> windows,
        IReadOnlyList<Platform> platforms, double scale, Random rng)
    {
        var routes = new List<ClimbRoute>();
        foreach (var w in windows)
        {
            var r = w.Bounds;
            // La fenêtre doit descendre jusqu'à lui (ou presque) et ne pas être trop haute.
            if (r.Bottom < feetY - 60 * scale || r.Top > feetY - 120 * scale || feetY - r.Top > MaxHeight * scale) continue;
            if (Math.Abs((r.Left + r.Right) / 2.0 - petX) > 1400 * scale) continue;
            foreach (int side in new[] { -1, 1 })
            {
                double wall = side < 0 ? r.Left : r.Right;
                double land = wall - side * 40 * scale;
                bool topFree = platforms.Any(p => p.OwnerId == w.Id && p.Y == r.Top && p.ContainsX(land));
                if (topFree) routes.Add(new ClimbRoute(w.Id, wall, side, r.Top, land));
            }
        }
        if (routes.Count == 0) return null;
        // Les plus proches d'abord, avec un peu de hasard.
        var near = routes.OrderBy(c => Math.Abs(c.WallX - petX)).Take(3).ToList();
        return near[rng.Next(near.Count)];
    }
}

/// <summary>Où se place sa fenêtre dans la pile des fenêtres de Windows.</summary>
public enum ZLayer
{
    /// <summary>Devant tout (il l'a décidé, ou on joue avec lui).</summary>
    Front,
    /// <summary>Juste devant la fenêtre sur laquelle il est posé, derrière celles qui la recouvrent.</summary>
    AboveWindow,
    /// <summary>Sur le bureau, derrière toutes les fenêtres.</summary>
    Desktop,
}

public readonly record struct ZContext(bool Interacting, bool WantsAttention, bool Curious, bool Punished,
    bool Talking, long? StandingOnWindow, bool Airborne);

public static class ZPolicy
{
    public static ZLayer Decide(ZContext c, ZLayer current)
    {
        if (c.Interacting || c.WantsAttention || c.Curious || c.Punished) return ZLayer.Front;
        if (c.Airborne) return current == ZLayer.Front ? ZLayer.Front : current;   // pas de changement en plein vol
        if (c.StandingOnWindow is > 0) return ZLayer.AboveWindow;
        return ZLayer.Desktop;
    }
}
