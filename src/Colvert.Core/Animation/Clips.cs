using Colvert.Core.Behavior;
using Colvert.Core.Emotion;

namespace Colvert.Core.Animation;

/// <summary>Les 4 directions dessinées sur les planches d'animation de Flo.</summary>
public enum ClipDirection { Front, ThreeQuarter, Profile, Back }

public enum ClipMode
{
    /// <summary>Joue une fois puis reste sur la dernière image.</summary>
    Once,
    /// <summary>Boucle ; avec LoopFrom, joue d'abord tout puis boucle à partir de cette image.</summary>
    Loop,
    /// <summary>Aller-retour.</summary>
    PingPong,
}

/// <summary>Quelle animation jouer : un clip, une direction, une plage d'images (indices 0 à 5), une façon de jouer.</summary>
public sealed record ClipPlan(string Name, ClipDirection Direction, int First, int Last, ClipMode Mode, double Fps, int LoopFrom = -1)
{
    /// <summary>Identité visuelle : changer de clé = fondu ; même clé = simple changement d'image.</summary>
    public string Key => $"{Name}/{Direction}/{First}-{Last}/{Mode}";
}

public static class ClipTimeline
{
    /// <summary>Indice de l'image (dans la rangée de 6) à afficher <paramref name="t"/> secondes après le début du clip.</summary>
    public static int FrameAt(ClipPlan p, double t)
    {
        int first = Math.Min(p.First, p.Last), last = Math.Max(p.First, p.Last);
        int n = last - first + 1;
        if (n <= 1) return first;
        int idx = (int)Math.Floor(Math.Max(0, t) * p.Fps);
        int rel = p.Mode switch
        {
            ClipMode.Once => Math.Min(idx, n - 1),
            ClipMode.PingPong => PingPong(idx, n),
            _ => Loop(idx, n, p.LoopFrom < 0 ? 0 : Math.Clamp(p.LoopFrom - first, 0, n - 1)),
        };
        return first + rel;
    }

    private static int Loop(int idx, int n, int from) => idx < n ? idx : from + (idx - n) % (n - from);

    private static int PingPong(int idx, int n)
    {
        int period = 2 * n - 2;
        int i = idx % period;
        return i < n ? i : period - i;
    }
}

/// <summary>
/// Choisit l'animation image par image (planches de Flo) qui correspond à ce que fait Colvert.
/// Null : on garde le pantin (corps, tête et pattes animés par le code), par exemple pour marcher.
/// </summary>
public static class ClipChooser
{
    /// <param name="hearts">Niveau d'amitié : à partir de 7 cœurs, une caresse lui fait des yeux en cœur.</param>
    /// <param name="stateTime">Secondes depuis le début de ce que fait Colvert.</param>
    public static ClipPlan? Choose(PetState s, Pose p, Mood m, double t, bool cursorNear, int hearts = 1, double stateTime = 0)
    {
        var dir = cursorNear ? ClipDirection.ThreeQuarter : ClipDirection.Front;
        switch (s)
        {
            case PetState.Petted: return new(hearts >= 7 ? "lovestruck" : "love", ClipDirection.Front, 0, 5, ClipMode.Once, 8);
            case PetState.Surprised: return new("surprise", ClipDirection.Front, 0, 5, ClipMode.Once, 10);
            case PetState.Held: return new("shock", ClipDirection.Front, 1, 4, ClipMode.PingPong, 8);
            case PetState.Falling: return new("shock", ClipDirection.Front, 2, 3, ClipMode.Loop, 10);
            case PetState.Grumpy: return new("angry", ClipDirection.Front, 0, 5, ClipMode.Once, 8);
            case PetState.Sulking: return new("sad", ClipDirection.Front, 0, 5, ClipMode.Loop, 3, LoopFrom: 3);
            case PetState.Cornered: return new("sad", ClipDirection.Back, 0, 5, ClipMode.PingPong, 2);
            case PetState.Sleeping: return new("sleepy_sit", ClipDirection.Front, 0, 5, ClipMode.Loop, 2.5, LoopFrom: 3);
            case PetState.Waving: return new("joy", ClipDirection.Front, 1, 2, ClipMode.PingPong, 5);
            case PetState.Tickled: return new("happy_tears", ClipDirection.Front, 0, 5, ClipMode.PingPong, 8);
            // Aïe : il voit des étoiles, puis se frotte la tête.
            case PetState.Ouch: return stateTime < 1.3
                ? new("sad", ClipDirection.Front, 5, 5, ClipMode.Once, 1)
                : new("sad", ClipDirection.Front, 4, 4, ClipMode.Once, 1);
            case PetState.Glued: return new("cry", ClipDirection.Front, 0, 5, ClipMode.PingPong, 3);
            case PetState.Dancing:
            {
                double cycle = Mod(t, 8);
                return cycle < 4
                    ? new("joy", cycle < 2 ? ClipDirection.Front : ClipDirection.ThreeQuarter, 3, 5, ClipMode.PingPong, 6)
                    : new("sing", cycle < 6 ? ClipDirection.Front : ClipDirection.Back, 0, 5, ClipMode.Loop, 5);
            }
            case PetState.Sitting when m == Mood.Sleepy:
                return new("sleepy_sit", ClipDirection.Front, 0, 2, ClipMode.PingPong, 3);
            case PetState.Idle:
                return p switch
                {
                    Pose.Joy => new("sing", dir, 0, 5, ClipMode.Loop, 4),
                    Pose.Laugh => new("laugh", dir, 0, 5, ClipMode.Once, 8),
                    Pose.Sad => new("sad", dir, 0, 5, ClipMode.Loop, 3, LoopFrom: 2),
                    Pose.Think when m == Mood.Sleepy => new("sleepy", dir, 0, 2, ClipMode.PingPong, 3),
                    Pose.Think when m == Mood.Bored => new("puzzled", dir, 0, 5, ClipMode.PingPong, 3),
                    Pose.Think => new("think", dir, 0, 5, ClipMode.Once, 4),
                    _ => null,
                };
            default:
                return null;
        }
    }

    private static double Mod(double a, double m) => ((a % m) + m) % m;
}
