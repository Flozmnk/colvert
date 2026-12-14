using Colvert.Core.Vitals;

namespace Colvert.Core.Save;

public sealed record NeedsDto(double Satiety, double Energy, double Happiness, double Fun)
{
    public static NeedsDto From(Needs n) => new(n.Satiety, n.Energy, n.Happiness, n.Fun);

    public Needs ToNeeds()
    {
        var n = new Needs { Satiety = Satiety, Energy = Energy, Happiness = Happiness, Fun = Fun };
        n.Clamp();
        return n;
    }
}

/// <summary>Tout ce qui survit à la fermeture de l'appli. Version 1 = étape 1.</summary>
public sealed record SaveData
{
    public int Version { get; init; } = 1;
    public string? Nickname { get; init; }
    public DateTime BirthUtc { get; init; }
    public DateTime LastSeenUtc { get; init; }
    public NeedsDto Needs { get; init; } = NeedsDto.From(new Needs());
    public bool DoNotDisturb { get; init; }

    public static SaveData New(DateTime nowUtc) => new() { BirthUtc = nowUtc, LastSeenUtc = nowUtc };
}
