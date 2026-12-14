using Colvert.Core.Vitals;

namespace Colvert.Core.Emotion;

public enum Mood { Sulking, Asleep, Sleepy, Hungry, Bored, Happy, Sad, Neutral }

public readonly record struct MoodFlags(bool Asleep, bool Sulking);

public static class MoodResolver
{
    public static Mood Resolve(Needs n, MoodFlags f)
    {
        if (f.Sulking) return Mood.Sulking;
        if (f.Asleep) return Mood.Asleep;
        if (n.Energy < 20) return Mood.Sleepy;
        if (n.Satiety < 25) return Mood.Hungry;
        if (n.Fun < 30) return Mood.Bored;
        if (n.Happiness > 75) return Mood.Happy;
        if (n.Happiness < 30) return Mood.Sad;
        return Mood.Neutral;
    }
}
