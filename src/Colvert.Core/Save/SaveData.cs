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

/// <summary>Tout ce qui survit à la fermeture de l'appli. Version 1 = étape 1, 2 = étape 2 (amitié, rancune, histoires, voix), 3 = étape 3 (vie quotidienne, réglages).</summary>
public sealed record SaveData
{
    public const int CurrentVersion = 3;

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

    // Étape 3 : vie quotidienne
    public string? LastGreetingKey { get; init; }
    public DateTime LastGiftUtc { get; init; } = DateTime.MinValue;
    public DateTime LastLetterUtc { get; init; } = DateTime.MinValue;
    public int NextLetter { get; init; }
    /// <summary>Objets offerts par Colvert → nombre d'exemplaires.</summary>
    public Dictionary<string, int> Collection { get; init; } = new();
    /// <summary>Occasions déjà fêtées (« 2027-01-01:NewYear »), pour ne les fêter qu'une fois.</summary>
    public List<string> CelebratedOccasions { get; init; } = new();

    // Étape 3 : réglages
    public double SizeFactor { get; init; } = 1.0;
    public double Volume { get; init; } = 0.7;
    public bool TeasingOn { get; init; }
    public bool StartWithWindows { get; init; } = true;
    /// <summary>Anniversaire de Flo, « jj-mm ».</summary>
    public string? UserBirthday { get; init; }

    public static SaveData New(DateTime nowUtc) => new() { BirthUtc = nowUtc, LastSeenUtc = nowUtc };
}
