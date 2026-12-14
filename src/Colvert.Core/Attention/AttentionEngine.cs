namespace Colvert.Core.Attention;

/// <param name="Blocked">Plein écran, Ne pas déranger, Colvert caché ou puni.</param>
/// <param name="PressureFactor">Accélération due à la rancune (1 à 3).</param>
public readonly record struct AttentionInput(double Fun, bool UserActive, bool Blocked, TimeSpan SinceCare, double PressureFactor);

/// <summary>Mode pot-de-colle : quand il s'ennuie, la pression monte et il vient embêter Flo, en 3 paliers.</summary>
public sealed class AttentionEngine
{
    public const double FunThreshold = 35;
    public static readonly TimeSpan CalmAfterCare = TimeSpan.FromMinutes(15);
    public static readonly double[] LevelSeconds = { 300, 600, 1200 };

    public double Pressure { get; private set; }

    public int Level
    {
        get
        {
            int level = 0;
            for (int i = 0; i < LevelSeconds.Length; i++)
                if (Pressure >= LevelSeconds[i]) level = i + 1;
            return level;
        }
    }

    public void Tick(AttentionInput i, TimeSpan dt)
    {
        if (i.Fun >= FunThreshold || i.Blocked || i.SinceCare < CalmAfterCare)
        {
            Pressure = 0;
            return;
        }
        if (!i.UserActive || dt <= TimeSpan.Zero) return;
        Pressure += dt.TotalSeconds * Math.Max(1, i.PressureFactor);
    }

    public void Reset() => Pressure = 0;

    /// <summary>Mode test : saute directement à un palier (0 à 3).</summary>
    public void ForceLevel(int level) =>
        Pressure = level <= 0 ? 0 : LevelSeconds[Math.Min(level, LevelSeconds.Length) - 1];
}
