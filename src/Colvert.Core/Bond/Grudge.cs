namespace Colvert.Core.Bond;

/// <summary>Rancune cachée : chaque punition la fait monter, elle rend Colvert plus collant ensuite.</summary>
public sealed class Grudge
{
    public const double PerPunish = 30;
    public const double PerCare = 2;
    public const double PerDay = 10;

    public Grudge(double value = 0)
    {
        Value = Math.Clamp(value, 0, 100);
    }

    public double Value { get; private set; }

    /// <summary>Multiplie la vitesse de la pression d'attention : de 1 (aucune rancune) à 3.</summary>
    public double PressureFactor => Math.Min(3, 1 + Value / 50);

    public void Punish() => Value = Math.Clamp(Value + PerPunish, 0, 100);
    public void Care() => Value = Math.Clamp(Value - PerCare, 0, 100);

    public void Decay(TimeSpan elapsed)
    {
        if (elapsed <= TimeSpan.Zero) return;
        Value = Math.Clamp(Value - PerDay * elapsed.TotalDays, 0, 100);
    }
}
