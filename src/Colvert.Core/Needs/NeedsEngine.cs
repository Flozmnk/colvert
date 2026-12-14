namespace Colvert.Core.Vitals;

public static class NeedsEngine
{
    public const double SatietyPerHour = 10;      // paresseux : il a faim plus vite
    public const double EnergyAwakePerHour = 6;
    public const double EnergyAsleepPerHour = 25;
    public const double FunIgnoredPerHour = 12;
    public const double FunCalmPerHour = 3;
    public const double HappinessDriftPerHour = 0.10;

    public static readonly TimeSpan OfflineCap = TimeSpan.FromHours(48);
    public const double OfflineRate = 0.25;

    public static void Tick(Needs n, TimeSpan dt, NeedsContext c)
    {
        double h = dt.TotalHours;
        if (h <= 0) return;

        n.Satiety -= SatietyPerHour * h;
        n.Energy += (c.Asleep ? EnergyAsleepPerHour : -EnergyAwakePerHour) * h;
        bool ignored = c.UserActive && !c.CaredRecently && !c.Asleep;
        n.Fun -= (ignored ? FunIgnoredPerHour : FunCalmPerHour) * h;
        n.Clamp();

        double mean = (n.Satiety + n.Energy + n.Fun) / 3;
        n.Happiness += (mean - n.Happiness) * Math.Min(1, HappinessDriftPerHour * h);
        n.Clamp();
    }

    /// <summary>Temps passé appli fermée : compte à 25 %, plafonné à 48 h, Colvert dort.</summary>
    public static void ApplyOffline(Needs n, TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero) return;
        if (elapsed > OfflineCap) elapsed = OfflineCap;
        var remaining = TimeSpan.FromTicks((long)(elapsed.Ticks * OfflineRate));
        var ctx = new NeedsContext(UserActive: false, CaredRecently: false, Asleep: true);
        while (remaining > TimeSpan.Zero)
        {
            var step = remaining > TimeSpan.FromHours(1) ? TimeSpan.FromHours(1) : remaining;
            Tick(n, step, ctx);
            remaining -= step;
        }
    }

    public static double FoodValue(FoodKind kind) => kind switch
    {
        FoodKind.Apple => 25,
        FoodKind.Cookie => 30,
        FoodKind.Cake => 40,
        _ => 25,
    };

    public static void Feed(Needs n, FoodKind kind)
    {
        n.Satiety += FoodValue(kind);
        n.Happiness += 10;
        n.Clamp();
    }

    public static void Pet(Needs n) { n.Fun += 10; n.Happiness += 5; n.Clamp(); }
    public static void Click(Needs n) { n.Fun += 3; n.Clamp(); }
    public static void BallKick(Needs n) { n.Fun += 6; n.Clamp(); }
    /// <summary>Jouer fatigue un peu (il est paresseux).</summary>
    public static void Play(Needs n, double fun = 8, double energy = 3) { n.Fun += fun; n.Happiness += 2; n.Energy -= energy; n.Clamp(); }
    public static void Tickle(Needs n) { n.Fun += 8; n.Happiness += 4; n.Clamp(); }
    public static void ClickSpam(Needs n) { n.Happiness -= 5; n.Clamp(); }
}
