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

/// <summary>Tout ce qui survit à la fermeture de l'appli. Version 1 = étape 1, 2 = étape 2 (amitié, rancune, histoires, voix).</summary>
public sealed record SaveData
{
    public const int CurrentVersion = 2;

    public int Version { get; init; } = CurrentVersion;
    public string? Nickname { get; init; }
    public DateTime BirthUtc { get; init; }
    public DateTime LastSeenUtc { get; init; }
    public NeedsDto Needs { get; init; } = NeedsDto.From(new Needs());
    public bool DoNotDisturb { get; init; }

    // Étape 2
    public double FriendshipPoints { get; init; }
    public double Grudge { get; init; }
    /// <summary>Index d'histoire → date où elle a été racontée (UTC).</summary>
    public Dictionary<int, DateTime> StoriesTold { get; init; } = new();
    public bool VoiceOn { get; init; } = true;
    public DateTime? SulkUntilUtc { get; init; }
    public DateTime? LastGrudgeDecayUtc { get; init; }

    public static SaveData New(DateTime nowUtc) => new() { BirthUtc = nowUtc, LastSeenUtc = nowUtc };
}
