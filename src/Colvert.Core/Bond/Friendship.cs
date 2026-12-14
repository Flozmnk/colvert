namespace Colvert.Core.Bond;

public enum BondEvent { Pet, Feed, BallKick, Click, TimeTogether, Punish }

/// <summary>Ce que l'amitié débloque ; la valeur est le niveau requis.</summary>
public enum Feature { SitOnWindows = 2, JumpToWindows = 3, Gifts = 4, Dance = 5, Letters = 6, Teasing = 7 }

/// <summary>L'amitié entre Flo et Colvert, en points ; affichée en cœurs (niveaux 1 à 10).</summary>
public sealed class Friendship
{
    public static readonly double[] Thresholds = { 0, 50, 120, 220, 350, 520, 730, 1000, 1350, 1800 };
    public const int MaxLevel = 10;
    public const double PetCapPerHour = 20;
    public const double ClickCapPerHour = 10;

    private DateTime _petWindow = DateTime.MinValue, _clickWindow = DateTime.MinValue;
    private double _petGained, _clickGained;

    public Friendship(double points = 0)
    {
        Points = Math.Max(0, points);
    }

    public double Points { get; private set; }
    public int Level => LevelFor(Points);

    /// <summary>Avancement vers le prochain cœur, de 0 à 1 (1 au niveau maximum).</summary>
    public double ProgressToNext
    {
        get
        {
            int level = Level;
            if (level >= MaxLevel) return 1;
            double lo = Thresholds[level - 1], hi = Thresholds[level];
            return Math.Clamp((Points - lo) / (hi - lo), 0, 1);
        }
    }

    public static int LevelFor(double points)
    {
        int level = 1;
        for (int i = 1; i < Thresholds.Length; i++)
            if (points >= Thresholds[i]) level = i + 1;
        return level;
    }

    public bool Has(Feature f) => Level >= (int)f;

    /// <summary>Mode test : fixe directement les points d'amitié.</summary>
    public void SetPoints(double points) => Points = Math.Max(0, points);

    /// <summary>Applique un événement et renvoie la variation réelle des points.</summary>
    public double Apply(BondEvent e, DateTime now)
    {
        double gain = e switch
        {
            BondEvent.Pet => Capped(2, PetCapPerHour, now, ref _petWindow, ref _petGained),
            BondEvent.Feed => 5,
            BondEvent.BallKick => 2,
            BondEvent.Click => Capped(1, ClickCapPerHour, now, ref _clickWindow, ref _clickGained),
            BondEvent.TimeTogether => 1,
            BondEvent.Punish => -10,
            _ => 0,
        };
        double before = Points;
        Points = Math.Max(0, Points + gain);
        return Points - before;
    }

    private static double Capped(double gain, double cap, DateTime now, ref DateTime window, ref double gained)
    {
        if (now - window >= TimeSpan.FromHours(1) || now < window)
        {
            window = now;
            gained = 0;
        }
        double allowed = Math.Max(0, Math.Min(gain, cap - gained));
        gained += allowed;
        return allowed;
    }
}
