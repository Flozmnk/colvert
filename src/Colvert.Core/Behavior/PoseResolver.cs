using Colvert.Core.Emotion;

namespace Colvert.Core.Behavior;

/// <summary>Les 14 poses de la planche de Flo. Les noms sont les clés de skin.json.</summary>
/// <remarks>Sit (assis, yeux ouverts) est fabriquée par tools/enrich_sprites.py à partir de Front et Sleep.</remarks>
public enum Pose { Front, Profile, Back, ThreeQuarter, Joy, Angry, Love, Sad, Surprised, Laugh, Walk, Wave, Sleep, Think, Sit }

public static class PoseResolver
{
    public static Pose Resolve(PetState s, Mood m, bool cursorNear, double t)
    {
        switch (s)
        {
            case PetState.Held:
            case PetState.Falling:
            case PetState.Surprised:
                return Pose.Surprised;
            case PetState.Walking:
            case PetState.GoingToTarget:
            case PetState.ChasingBall:
                return Pose.Profile;
            case PetState.Sleeping: return Pose.Sleep;
            case PetState.Petted: return Pose.Love;
            case PetState.Sulking: return Pose.Sad;
            case PetState.Eating: return Pose.Joy;
            case PetState.Sitting: return Pose.Sit;
            case PetState.Cornered: return Pose.Back;
            case PetState.Waving: return Pose.Wave;
            case PetState.Jumping: return Pose.Joy;
            case PetState.Grumpy: return Pose.Angry;
            case PetState.Tickled: return Pose.Laugh;
            case PetState.Ouch: return Pose.Sad;
            case PetState.Climbing: return Pose.Back;
            case PetState.Hiding: return Pose.ThreeQuarter;
            case PetState.Dancing: return PositiveMod(t, 4) < 3 ? Pose.Joy : Pose.Laugh;
            case PetState.Glued:
            {
                double c = PositiveMod(t, 9);
                return c < 3 ? Pose.Front : c < 6 ? Pose.Sad : Pose.Think;
            }
        }

        // Idle
        if (cursorNear) return Pose.ThreeQuarter;
        double cycle = PositiveMod(t, 20);
        return m switch
        {
            Mood.Happy => cycle < 6 ? Pose.Joy : cycle < 8 ? Pose.Laugh : Pose.Front,
            Mood.Hungry or Mood.Sad => Pose.Sad,
            Mood.Bored or Mood.Sleepy => Pose.Think,
            _ => cycle >= 16 ? Pose.Think : cycle >= 10 && cycle < 12 ? Pose.ThreeQuarter : Pose.Front,   // il regarde autour de lui
        };
    }

    private static double PositiveMod(double a, double m) => ((a % m) + m) % m;
}
