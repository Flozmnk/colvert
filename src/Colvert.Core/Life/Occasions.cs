namespace Colvert.Core.Life;

public enum Occasion { NewYear, UserBirthday, PetBirthday, Winter }

public static class Occasions
{
    /// <param name="userBirthday">Jour et mois de l'anniversaire de Flo (l'année est ignorée), ou null.</param>
    /// <param name="petBirth">Jour du premier lancement de Colvert.</param>
    public static IReadOnlyList<Occasion> For(DateOnly today, DateOnly? userBirthday, DateOnly petBirth)
    {
        var list = new List<Occasion>();
        if (today.Month == 1 && today.Day == 1) list.Add(Occasion.NewYear);
        if (userBirthday is { } ub && SameDay(today, ub)) list.Add(Occasion.UserBirthday);
        if (today.Year > petBirth.Year && SameDay(today, petBirth)) list.Add(Occasion.PetBirthday);
        if (today.Month is 12 or 1 or 2) list.Add(Occasion.Winter);
        return list;
    }

    /// <summary>Un 29 février se fête le 28 les années non bissextiles.</summary>
    private static bool SameDay(DateOnly today, DateOnly d)
    {
        if (d.Month == 2 && d.Day == 29 && !DateTime.IsLeapYear(today.Year))
            return today.Month == 2 && today.Day == 28;
        return today.Month == d.Month && today.Day == d.Day;
    }

    public static string Category(Occasion o) => o switch
    {
        Occasion.NewYear => "newyear",
        Occasion.UserBirthday => "birthday_user",
        Occasion.PetBirthday => "birthday_pet",
        _ => "winter",
    };

    /// <summary>« 14-03 » → 14 mars. Null si le texte n'est pas une date valide.</summary>
    public static DateOnly? ParseDayMonth(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var parts = text.Trim().Split('-', '/', '.', ' ');
        if (parts.Length < 2 || !int.TryParse(parts[0], out int day) || !int.TryParse(parts[1], out int month)) return null;
        if (month < 1 || month > 12 || day < 1 || day > DateTime.DaysInMonth(2024, month)) return null;
        return new DateOnly(2024, month, day);
    }
}
