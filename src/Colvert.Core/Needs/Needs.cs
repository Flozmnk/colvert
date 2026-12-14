namespace Colvert.Core.Vitals;

/// <summary>Les quatre jauges de Colvert, de 10 à 100 (100 = bien).</summary>
public sealed class Needs
{
    public const double Min = 10;
    public const double Max = 100;

    public double Satiety { get; set; } = 80;
    public double Energy { get; set; } = 80;
    public double Happiness { get; set; } = 70;
    public double Fun { get; set; } = 70;

    public void Clamp()
    {
        Satiety = Math.Clamp(Satiety, Min, Max);
        Energy = Math.Clamp(Energy, Min, Max);
        Happiness = Math.Clamp(Happiness, Min, Max);
        Fun = Math.Clamp(Fun, Min, Max);
    }
}

/// <param name="UserActive">Flo a touché clavier ou souris dans la dernière minute.</param>
/// <param name="CaredRecently">Flo s'est occupé de Colvert dans les 10 dernières minutes.</param>
public readonly record struct NeedsContext(bool UserActive, bool CaredRecently, bool Asleep);

public enum FoodKind { Apple, Cookie, Cake }
