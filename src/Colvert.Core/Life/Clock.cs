namespace Colvert.Core.Life;

public enum DayPeriod { Morning, Noon, Afternoon, Evening, Night }

/// <summary>L'heure qu'il est pour Colvert (heure locale de Flo).</summary>
public static class Clock
{
    public static DayPeriod PeriodOf(DateTime local)
    {
        double h = local.Hour + local.Minute / 60.0;
        if (h >= 6 && h < 11.5) return DayPeriod.Morning;
        if (h >= 11.5 && h < 14) return DayPeriod.Noon;
        if (h >= 14 && h < 19) return DayPeriod.Afternoon;
        if (h >= 19 && h < 23) return DayPeriod.Evening;
        return DayPeriod.Night;
    }

    public static string Category(DayPeriod p) => p switch
    {
        DayPeriod.Morning => "morning",
        DayPeriod.Noon => "noon",
        DayPeriod.Afternoon => "afternoon",
        DayPeriod.Evening => "evening",
        _ => "night",
    };

    /// <summary>Entre minuit et 7 h, Colvert dort (quoi que dise sa jauge d'énergie).</summary>
    public static bool IsNightSleep(DateTime local) => local.Hour < 7;

    /// <summary>Entre 23 h et minuit, il bâille.</summary>
    public static bool IsBedtime(DateTime local) => local.Hour == 23;

    /// <summary>Clé unique d'une période d'une journée, pour ne saluer qu'une fois par période.</summary>
    public static string PeriodKey(DateTime local)
    {
        var p = PeriodOf(local);
        var day = p == DayPeriod.Night && local.Hour < 6 ? local.Date.AddDays(-1) : local.Date;
        return $"{day:yyyy-MM-dd}:{p}";
    }
}
